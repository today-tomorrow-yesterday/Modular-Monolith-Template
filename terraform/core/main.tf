# ─── EventBridge Event Bus ────────────────────────────────────────────────────

resource "aws_cloudwatch_event_bus" "this" {
  name = "${var.project_name}-${var.environment}"
  tags = local.tags
}

# ─── ECS Cluster ──────────────────────────────────────────────────────────────

module "ecs_cluster" {
  source = "../terraform-modules/ecs-cluster"

  name = "${var.project_name}-${var.environment}"

  configuration = {
    execute_command_configuration = {
      logging = "DEFAULT"
    }
  }

  settings = {
    containerInsights = {
      name  = "containerInsights"
      value = var.environment == "prod" ? "enabled" : "disabled"
    }
  }

  tags = local.tags
}

resource "aws_cloudwatch_log_group" "ecs_exec" {
  name              = "/aws/ecs/${var.project_name}-${var.environment}/exec"
  retention_in_days = var.log_retention_days

  tags = local.tags
}

# ECR repositories — created once (typically in dev); shared across environments via image tags
resource "aws_ecr_repository" "services" {
  for_each = var.create_ecr_repos ? toset(var.ecr_repository_names) : toset([])

  name                 = each.value
  image_tag_mutability = "MUTABLE"
  force_delete         = false

  image_scanning_configuration {
    scan_on_push = true
  }

  tags = local.tags
}

resource "aws_ecr_lifecycle_policy" "services" {
  for_each   = aws_ecr_repository.services
  repository = each.value.name

  policy = jsonencode({
    rules = [
      {
        rulePriority = 1
        description  = "Keep last 20 tagged images, expire untagged after 1 day"
        selection = {
          tagStatus   = "untagged"
          countType   = "sinceImagePushed"
          countUnit   = "days"
          countNumber = 1
        }
        action = { type = "expire" }
      },
      {
        rulePriority = 2
        description  = "Keep last 20 tagged images"
        selection = {
          tagStatus   = "tagged"
          countType   = "imageCountMoreThan"
          countNumber = 20
        }
        action = { type = "expire" }
      }
    ]
  })
}
