locals {
  name_prefix = "${var.service_name}-${var.environment}"
}

# --- CloudWatch Log Group ---

resource "aws_cloudwatch_log_group" "this" {
  name              = "/ecs/${local.name_prefix}"
  retention_in_days = var.log_retention_days

  tags = var.tags
}

# --- Security Groups ---

resource "aws_security_group" "alb" {
  name        = "${local.name_prefix}-alb"
  description = "ALB security group for ${local.name_prefix}"
  vpc_id      = data.aws_vpc.this.id

  ingress {
    description = "HTTPS from internet"
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  ingress {
    description = "HTTP from internet (redirect to HTTPS)"
    from_port   = 80
    to_port     = 80
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  egress {
    description = "To ECS tasks"
    from_port   = var.container_port
    to_port     = var.container_port
    protocol    = "tcp"
    self        = false
    cidr_blocks = [data.aws_vpc.this.cidr_block]
  }

  tags = merge(var.tags, { Name = "${local.name_prefix}-alb" })
}

resource "aws_security_group" "ecs" {
  name        = "${local.name_prefix}-ecs"
  description = "ECS tasks security group for ${local.name_prefix}"
  vpc_id      = data.aws_vpc.this.id

  ingress {
    description     = "From ALB"
    from_port       = var.container_port
    to_port         = var.container_port
    protocol        = "tcp"
    security_groups = [aws_security_group.alb.id]
  }

  egress {
    description = "Allow all outbound"
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = merge(var.tags, { Name = "${local.name_prefix}-ecs" })
}

# --- Load Balancer ---

module "alb" {
  source = "../load-balancer"

  name     = local.name_prefix
  internal = var.internal
  subnets  = data.aws_subnets.public.ids

  security_groups = [aws_security_group.alb.id]

  tags = var.tags
}

# --- Target Group ---

module "target_group" {
  source = "../load-balancer-target-group"

  name        = local.name_prefix
  port        = var.container_port
  protocol    = "HTTP"
  target_type = "ip"
  vpc_id      = data.aws_vpc.this.id

  health_check = {
    enabled             = true
    path                = var.health_check_path
    port                = "traffic-port"
    protocol            = "HTTP"
    healthy_threshold   = 3
    unhealthy_threshold = 3
    timeout             = 5
    interval            = 30
    matcher             = "200-399"
  }

  tags = var.tags
}

# --- Listeners ---

module "https_listener" {
  source = "../load-balancer-listener"

  load_balancer_arn = module.alb.load_balancer.arn
  port              = 443
  protocol          = "HTTPS"
  certificate_arn   = data.aws_acm_certificate.this.arn

  default_action = {
    type             = "forward"
    target_group_arn = module.target_group.arn
  }

  tags = var.tags
}

module "http_redirect" {
  source = "../load-balancer-listener"

  load_balancer_arn = module.alb.load_balancer.arn
  port              = 80
  protocol          = "HTTP"

  default_action = {
    type = "redirect"
    redirect = {
      port        = "443"
      protocol    = "HTTPS"
      status_code = "HTTP_301"
    }
  }

  tags = var.tags
}

# --- Container Definition ---

module "container_definition" {
  source = "../ecs-container-definition"

  name      = var.service_name
  image     = var.container_image
  cpu       = var.cpu
  memory    = var.memory
  essential = true

  portMappings = [
    {
      containerPort = var.container_port
      protocol      = "tcp"
    }
  ]

  environment = [for k, v in var.container_environment : { name = k, value = v }]
  secrets     = var.container_secrets

  logConfiguration = {
    logDriver = "awslogs"
    options = {
      "awslogs-group"         = aws_cloudwatch_log_group.this.name
      "awslogs-region"        = data.aws_region.current.name
      "awslogs-stream-prefix" = var.service_name
    }
  }
}

# --- ECS Task ---

module "ecs_task" {
  source = "../ecs-task"

  family                   = local.name_prefix
  cpu                      = var.cpu
  memory                   = var.memory
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  execution_role_arn       = aws_iam_role.task_execution.arn
  task_role_arn            = aws_iam_role.task.arn

  container_definitions = jsonencode([module.container_definition.definition])

  tags = var.tags
}

# --- ECS Service ---

module "ecs_service" {
  source = "../ecs-service"

  name            = local.name_prefix
  cluster         = var.ecs_cluster_arn
  task_definition = module.ecs_task.arn
  desired_count   = var.desired_count

  launch_type            = "FARGATE"
  enable_execute_command = var.enable_execute_command

  network_configuration = {
    subnets          = data.aws_subnets.private.ids
    security_groups  = [aws_security_group.ecs.id]
    assign_public_ip = false
  }

  load_balancer = {
    target_group_arn = module.target_group.arn
    container_name   = var.service_name
    container_port   = var.container_port
  }

  depends_on = [module.https_listener]

  tags = var.tags
}

# --- Route53 Record ---

resource "aws_route53_record" "this" {
  count = var.create_route53_record ? 1 : 0

  zone_id = data.aws_route53_zone.this.zone_id
  name    = "${var.dns_subdomain}.${trimsuffix(var.hosted_zone_name, ".")}"
  type    = "A"

  alias {
    name                   = module.alb.load_balancer.dns_name
    zone_id                = module.alb.load_balancer.zone_id
    evaluate_target_health = true
  }
}
