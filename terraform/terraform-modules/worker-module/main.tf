locals {
  name_prefix = "${var.service_name}-${var.environment}"
}

# --- CloudWatch Log Group ---

resource "aws_cloudwatch_log_group" "this" {
  name              = "/ecs/${local.name_prefix}"
  retention_in_days = var.log_retention_days

  tags = var.tags
}

# --- Security Group ---

resource "aws_security_group" "ecs" {
  name        = "${local.name_prefix}-ecs"
  description = "ECS worker security group for ${local.name_prefix}"
  vpc_id      = data.aws_vpc.this.id

  egress {
    description = "Allow all outbound"
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = merge(var.tags, { Name = "${local.name_prefix}-ecs" })
}

# --- Container Definition ---

module "container_definition" {
  source = "../ecs-container-definition"

  name      = var.service_name
  image     = var.container_image
  cpu       = var.cpu
  memory    = var.memory
  essential = true

  portMappings = []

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

  tags = var.tags
}
