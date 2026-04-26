# ecs-task

Wrapper around `aws_ecs_task_definition`. Handles Fargate task definitions with awsvpc networking. Supports EFS volumes, placement constraints, runtime platform overrides, and ephemeral storage configuration.

## Resources Created

- `aws_ecs_task_definition`

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `family` | yes | — | Task definition family name |
| `container_definitions` | yes | — | JSON-encoded container definition list |
| `cpu` | no | `1024` | Task-level CPU units |
| `memory` | no | `2048` | Task-level memory in MiB |
| `network_mode` | no | `awsvpc` | Docker networking mode |
| `requires_compatibilities` | no | `[FARGATE]` | Launch type compatibility |
| `execution_role_arn` | no | `null` | Task execution role ARN |
| `task_role_arn` | no | `null` | Task IAM role ARN |
| `runtime_platform` | no | `{LINUX, X86_64}` | OS and CPU architecture |
| `track_latest` | no | `true` | Track the latest active revision |
| `volumes` | no | `null` | EFS or Docker volume configurations |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `arn` | Task definition ARN |
| `family` | Task definition family |
| `revision` | Current revision number |

## Example

```hcl
module "ecs_task" {
  source = "../terraform-modules/ecs-task"

  family                   = "my-service-dev"
  cpu                      = 512
  memory                   = 1024
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  execution_role_arn       = aws_iam_role.task_execution.arn
  task_role_arn            = aws_iam_role.task.arn

  container_definitions = jsonencode([module.container.definition])

  tags = { Environment = "dev" }
}
```
