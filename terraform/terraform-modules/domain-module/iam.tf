resource "aws_iam_role" "service" {
  name                 = "${var.service_name}-${var.environment}-service"
  permissions_boundary = var.permissions_boundary_arn

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect    = "Allow"
        Principal = { Service = "ecs.amazonaws.com" }
        Action    = "sts:AssumeRole"
      }
    ]
  })

  tags = var.tags
}

resource "aws_iam_role" "task_execution" {
  name                 = "${var.service_name}-${var.environment}-task-execution"
  permissions_boundary = var.permissions_boundary_arn

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect    = "Allow"
        Principal = { Service = "ecs-tasks.amazonaws.com" }
        Action    = "sts:AssumeRole"
        Condition = {
          StringEquals = {
            "aws:SourceAccount" = data.aws_caller_identity.current.account_id
          }
        }
      }
    ]
  })

  managed_policy_arns = ["arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"]

  tags = var.tags
}

resource "aws_iam_role" "task" {
  name                 = "${var.service_name}-${var.environment}-task"
  permissions_boundary = var.permissions_boundary_arn

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect    = "Allow"
        Principal = { Service = "ecs-tasks.amazonaws.com" }
        Action    = "sts:AssumeRole"
        Condition = {
          StringEquals = {
            "aws:SourceAccount" = data.aws_caller_identity.current.account_id
          }
        }
      }
    ]
  })

  tags = var.tags
}

locals {
  _infra_trust_statements = concat(
    var.infrastructure_role_trusted_arns == null ? [] : [
      {
        Effect    = "Allow"
        Principal = { AWS = var.infrastructure_role_trusted_arns }
        Action    = "sts:AssumeRole"
      }
    ],
    var.github_oidc_provider_arn == null ? [] : [
      {
        Effect    = "Allow"
        Principal = { Federated = var.github_oidc_provider_arn }
        Action    = "sts:AssumeRoleWithWebIdentity"
        Condition = {
          # sub wildcard allows all branches/events — tighten per environment before prod
          # (e.g. "repo:org/repo:ref:refs/heads/main" or "repo:org/repo:environment:prod")
          StringLike = {
            "token.actions.githubusercontent.com:sub" = "repo:${var.github_org}/${var.github_repo}:*"
          }
          StringEquals = {
            "token.actions.githubusercontent.com:aud" = "sts.amazonaws.com"
          }
        }
      }
    ],
    # Fallback: if no principals configured, restrict access so the role is syntactically valid
    # but unreachable until a principal is added via the variables above.
    var.infrastructure_role_trusted_arns == null && var.github_oidc_provider_arn == null ? [
      {
        Effect    = "Deny"
        Principal = { AWS = "arn:aws:iam::${data.aws_caller_identity.current.account_id}:root" }
        Action    = "sts:AssumeRole"
        Condition = {
          StringEquals = { "aws:RequestedRegion" = "NONE" }
        }
      }
    ] : []
  )
}

resource "aws_iam_role" "infrastructure" {
  name                 = "${var.service_name}-${var.environment}-infrastructure"
  permissions_boundary = var.permissions_boundary_arn

  assume_role_policy = jsonencode({
    Version   = "2012-10-17"
    Statement = local._infra_trust_statements
  })

  tags = var.tags
}
