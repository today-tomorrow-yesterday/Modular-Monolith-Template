# ecs-cluster

Thin wrapper around `aws_ecs_cluster` with support for execute command configuration, Container Insights, and Service Connect defaults.

## Resources Created

- `aws_ecs_cluster`

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `name` | yes | — | Cluster name |
| `settings` | no | Container Insights enabled | Map of cluster settings (`name`/`value` pairs) |
| `configuration` | no | `{}` | Execute command configuration block (logging, KMS) |
| `service_connect_defaults` | no | `null` | Default Service Connect namespace |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `name` | Cluster name |
| `arn` | Cluster ARN |

## Example

```hcl
module "ecs_cluster" {
  source = "../terraform-modules/ecs-cluster"

  name = "my-project-dev"

  configuration = {
    execute_command_configuration = {
      logging = "DEFAULT"
    }
  }

  settings = {
    containerInsights = {
      name  = "containerInsights"
      value = "enabled"
    }
  }

  tags = { Environment = "dev" }
}
```
