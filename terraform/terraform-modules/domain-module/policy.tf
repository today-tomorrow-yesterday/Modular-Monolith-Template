locals {
  log_group_arn = aws_cloudwatch_log_group.this.arn
}

# --- Service Role ---

resource "aws_iam_role_policy" "service" {
  name = "${var.service_name}-${var.environment}-service"
  role = aws_iam_role.service.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = concat(
      [
        {
          Sid    = "ELBPermissions"
          Effect = "Allow"
          Action = [
            "elasticloadbalancing:DeregisterInstancesFromLoadBalancer",
            "elasticloadbalancing:DeregisterTargets",
            "elasticloadbalancing:Describe*",
            "elasticloadbalancing:RegisterInstancesWithLoadBalancer",
            "elasticloadbalancing:RegisterTargets",
            "ec2:Describe*",
            "ec2:AuthorizeSecurityGroupIngress"
          ]
          Resource = "*"
        },
        {
          Sid    = "ECSPermissions"
          Effect = "Allow"
          Action = [
            "ecs:DescribeServices",
            "ecs:UpdateService"
          ]
          Resource = "*"
        }
      ],
      [for stmt in var.service_role_policy_statements : stmt]
    )
  })
}

# --- Task Execution Role ---

resource "aws_iam_role_policy" "task_execution" {
  name = "${var.service_name}-${var.environment}-task-execution"
  role = aws_iam_role.task_execution.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = concat(
      [
        {
          Sid    = "SecretsManagerAccess"
          Effect = "Allow"
          Action = [
            "secretsmanager:GetSecretValue",
            "secretsmanager:DescribeSecret"
          ]
          Resource = length(var.secret_arns) > 0 ? var.secret_arns : ["arn:aws:secretsmanager:${data.aws_region.current.name}:${data.aws_caller_identity.current.account_id}:secret:${var.environment}/${var.service_name}/*"]
        },
        {
          Sid    = "SSMParameterAccess"
          Effect = "Allow"
          Action = ["ssm:GetParameters"]
          Resource = ["arn:aws:ssm:${data.aws_region.current.name}:${data.aws_caller_identity.current.account_id}:parameter/${var.environment}/${var.service_name}/*"]
        },
        {
          Sid    = "CloudWatchLogs"
          Effect = "Allow"
          Action = [
            "logs:CreateLogStream",
            "logs:PutLogEvents"
          ]
          Resource = "${local.log_group_arn}:*"
        }
      ],
      length(var.kms_key_arns) == 0 ? [] : [
        {
          Sid      = "KMSDecrypt"
          Effect   = "Allow"
          Action   = ["kms:Decrypt", "kms:GenerateDataKey"]
          Resource = var.kms_key_arns
        }
      ],
      [for stmt in var.task_execution_role_policy_statements : stmt]
    )
  })
}

# --- Task Role ---

resource "aws_iam_role_policy" "task" {
  name = "${var.service_name}-${var.environment}-task"
  role = aws_iam_role.task.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = concat(
      length(var.sqs_queue_arns) == 0 ? [] : [
        {
          Sid    = "SQSConsume"
          Effect = "Allow"
          Action = [
            "sqs:ReceiveMessage",
            "sqs:DeleteMessage",
            "sqs:GetQueueAttributes",
            "sqs:ChangeMessageVisibility"
          ]
          Resource = var.sqs_queue_arns
        }
      ],
      length(var.event_bus_arns) == 0 ? [] : [
        {
          Sid      = "EventBridgePublish"
          Effect   = "Allow"
          Action   = ["events:PutEvents"]
          Resource = var.event_bus_arns
        }
      ],
      [
        {
          Sid    = "ECSExec"
          Effect = "Allow"
          Action = [
            "ssmmessages:CreateControlChannel",
            "ssmmessages:CreateDataChannel",
            "ssmmessages:OpenControlChannel",
            "ssmmessages:OpenDataChannel"
          ]
          Resource = "*"
        }
      ],
      [for stmt in var.task_role_policy_statements : stmt]
    )
  })
}

# --- Infrastructure Role ---

resource "aws_iam_role_policy" "infrastructure" {
  name = "${var.service_name}-${var.environment}-infrastructure"
  role = aws_iam_role.infrastructure.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = concat(
      [
        {
          Sid    = "ECSDeployPermissions"
          Effect = "Allow"
          Action = [
            "ecs:RegisterTaskDefinition",
            "ecs:DeregisterTaskDefinition",
            "ecs:DescribeTaskDefinition",
            "ecs:DescribeServices",
            "ecs:UpdateService",
            "ecs:DescribeTasks",
            "ecs:ListTasks"
          ]
          Resource = "*"
        },
        {
          Sid    = "ECRReadPermissions"
          Effect = "Allow"
          Action = [
            "ecr:GetAuthorizationToken",
            "ecr:BatchCheckLayerAvailability",
            "ecr:GetDownloadUrlForLayer",
            "ecr:BatchGetImage",
            "ecr:DescribeRepositories",
            "ecr:ListImages",
            "ecr:DescribeImages"
          ]
          Resource = "*"
        },
        {
          Sid    = "IAMPassRole"
          Effect = "Allow"
          Action = ["iam:PassRole"]
          Resource = [
            aws_iam_role.task_execution.arn,
            aws_iam_role.task.arn
          ]
        }
      ],
      [for stmt in var.infrastructure_role_policy_statements : stmt]
    )
  })
}
