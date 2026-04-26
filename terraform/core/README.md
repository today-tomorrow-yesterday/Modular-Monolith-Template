# core — ECS Cluster and ECR Repositories

Creates the shared ECS cluster and ECR image repositories for a given environment. All services in that environment run on this cluster.

## Resources Created

| Resource | Description |
|---|---|
| `aws_ecs_cluster` | ECS cluster (`{project}-{env}`). Container Insights enabled in `prod`. |
| `aws_cloudwatch_log_group` | ECS Exec session log group (`/aws/ecs/{project}-{env}/exec`) |
| `aws_ecr_repository` | ECR repositories — created only when `create_ecr_repos = true` |
| `aws_ecr_lifecycle_policy` | Expires untagged images after 1 day; keeps last 20 tagged images |

## Dependencies

- `core-network/` must be applied first

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `project_name` | yes | — | Resource name prefix |
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `log_retention_days` | no | `30` | CloudWatch log retention in days |
| `create_ecr_repos` | no | `false` | Create ECR repositories. Set `true` in dev only — repos are shared across environments. |
| `ecr_repository_names` | no | `[modular-api-sampleorders, modular-api-samplesales]` | Names of repositories to create |
| `aws_region` | no | `us-east-1` | AWS region |
| `tags` | no | `{}` | Extra resource tags |

## Outputs

| Output | Description |
|---|---|
| `ecs_cluster_name` | ECS cluster name |
| `ecs_cluster_arn` | ECS cluster ARN — consumed by `sample-orders/` and `sample-sales/` |
| `ecr_repository_urls` | Map of repo name → URL (empty when `create_ecr_repos = false`) |

## State

```
s3://{TF_STATE_BUCKET}/core/{env}/terraform.tfstate
```

## Per-Environment Config

| Environment | log_retention_days | create_ecr_repos |
|---|---|---|
| dev | 7 | true |
| qua | 30 | false |
| prod | 90 | false |

## Applying

```bash
terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply -var-file="config/dev.tfvars"
```

## Notes

- ECR repositories are created once in `dev` and reused by all environments. Images are promoted across environments by changing the image tag — not by creating new repos.
- Container Insights adds ~$0.35 per million metrics. Enabled in `prod` only by default.
