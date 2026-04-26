# ecs-container-definition

Builds an ECS container definition map from typed inputs. Outputs a `definition` map ready to be passed to `jsonencode()` in an `aws_ecs_task_definition`. Null fields are automatically stripped from the output so the JSON stays clean.

No AWS resources are created — this module is pure configuration.

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `name` | yes | — | Container name |
| `image` | yes | — | Docker image URI |
| `cpu` | no | `null` | CPU units to reserve |
| `memory` | no | `null` | Hard memory limit in MiB |
| `essential` | no | `null` | Whether the container is essential |
| `portMappings` | no | `null` | List of port mapping objects (`containerPort`, `protocol`) |
| `environment` | no | `[]` | List of `{name, value}` environment variables |
| `secrets` | no | `null` | List of `{name, valueFrom}` secrets from SSM/Secrets Manager |
| `logConfiguration` | no | `{}` | Log driver config (`logDriver`, `options`) |
| `healthCheck` | no | `null` | Container health check (`command`, `interval`, `retries`) |
| `startTimeout` | no | `30` | Seconds before dependency resolution times out |
| `stopTimeout` | no | `120` | Seconds before container is force-killed on stop |
| `readonlyRootFilesystem` | no | `false` | Mount root filesystem as read-only |

## Outputs

| Output | Description |
|---|---|
| `name` | Container name |
| `definition` | Container definition map — pass to `jsonencode([module.container.definition])` |

## Example

```hcl
module "container" {
  source = "../terraform-modules/ecs-container-definition"

  name      = "my-service"
  image     = "123456789.dkr.ecr.us-east-1.amazonaws.com/my-service:latest"
  cpu       = 512
  memory    = 1024
  essential = true

  portMappings = [{ containerPort = 8080, protocol = "tcp" }]

  environment = [
    { name = "ASPNETCORE_ENVIRONMENT", value = "Development" }
  ]

  secrets = [
    { name = "DB_PASSWORD", valueFrom = "arn:aws:secretsmanager:..." }
  ]

  logConfiguration = {
    logDriver = "awslogs"
    options = {
      "awslogs-group"         = "/ecs/my-service-dev"
      "awslogs-region"        = "us-east-1"
      "awslogs-stream-prefix" = "my-service"
    }
  }
}

# Then in the task definition:
container_definitions = jsonencode([module.container.definition])
```
