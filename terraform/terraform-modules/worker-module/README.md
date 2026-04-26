# worker-module

Composes infrastructure for a background ECS service that has no inbound HTTP traffic — a queue consumer, scheduled job runner, or event processor. Identical IAM posture to `domain-module` but without the ALB, target group, listeners, or Route53 record.

## What It Creates

```
ECS Fargate Service (awsvpc, circuit breaker + rollback)
    │
    ├── Task Definition (Linux/X86_64)
    ├── CloudWatch Log Group (/ecs/{service}-{env})
    └── Security Group: ECS (egress only — no inbound)
```

**IAM roles created:**

| Role | Purpose |
|---|---|
| `{service}-{env}-task-execution` | Pulls images, writes logs, reads secrets + SSM params |
| `{service}-{env}-task` | Runtime — SQS consume, EventBridge publish, ECS Exec |
| `{service}-{env}-infrastructure` | CI/CD deploy role (GitHub OIDC or static ARN trust) |

*No service role* — workers don't register with an ALB.

## Variables

### Naming / Context

| Variable | Required | Default | Description |
|---|---|---|---|
| `service_name` | yes | — | Short service name (e.g. `sample-orders-worker`) |
| `environment` | yes | — | `dev`, `qua`, or `prod` |

### Networking

| Variable | Required | Default | Description |
|---|---|---|---|
| `vpc_name` | yes | — | `Name` tag of the VPC |

### ECS / Container

| Variable | Required | Default | Description |
|---|---|---|---|
| `ecs_cluster_arn` | yes | — | ECS cluster ARN |
| `container_image` | yes | — | Full ECR image URI |
| `cpu` | no | `512` | Task CPU units |
| `memory` | no | `1024` | Task memory in MiB |
| `desired_count` | no | `1` | Running task count |
| `log_retention_days` | no | `30` | CloudWatch log group retention |
| `enable_execute_command` | no | `false` | Enable ECS Exec for debugging |
| `container_environment` | no | `{}` | Map of env vars injected into the container |
| `container_secrets` | no | `[]` | List of `{name, valueFrom}` Secrets Manager references |

### IAM

| Variable | Required | Default | Description |
|---|---|---|---|
| `sqs_queue_arns` | no | `[]` | Queue ARNs the task may consume |
| `event_bus_arns` | no | `[]` | Bus ARNs the task may publish to |
| `secret_arns` | no | `[]` | Specific secret ARNs |
| `kms_key_arns` | no | `[]` | KMS key ARNs for decryption |
| `github_oidc_provider_arn` | no | `null` | OIDC provider ARN for infrastructure role |
| `github_org` | no | `""` | GitHub org for OIDC trust |
| `github_repo` | no | `""` | GitHub repo for OIDC trust |
| `infrastructure_role_trusted_arns` | no | `null` | Static ARN trust for infrastructure role |
| `*_role_policy_statements` | no | `[]` | Extra IAM statements per role |

## Outputs

| Output | Description |
|---|---|
| `ecs_service_name` | ECS service name |
| `ecs_service_id` | ECS service ID |
| `log_group_name` | CloudWatch log group name |
| `ecs_security_group_id` | ECS tasks security group ID |
| `task_role_arn` | Task IAM role ARN |
| `task_execution_role_arn` | Task execution IAM role ARN |
| `infrastructure_role_arn` | Infrastructure (CI/CD) IAM role ARN |

## Example

```hcl
module "worker" {
  source = "../terraform-modules/worker-module"

  service_name = "sample-orders-worker"
  environment  = "dev"

  vpc_name        = "my-project-dev"
  ecs_cluster_arn = data.terraform_remote_state.core.outputs.ecs_cluster_arn

  container_image    = "123456789.dkr.ecr.us-east-1.amazonaws.com/my-worker:latest"
  cpu                = 512
  memory             = 1024
  desired_count      = 1
  log_retention_days = 7

  container_environment = {
    ASPNETCORE_ENVIRONMENT = "Development"
    SQS_QUEUE_URL          = module.event_integration.queue_url
  }

  sqs_queue_arns = [module.event_integration.queue_arn]

  github_oidc_provider_arn = "arn:aws:iam::123456789:oidc-provider/token.actions.githubusercontent.com"
  github_org               = "my-org"
  github_repo              = "my-repo"

  tags = { Environment = "dev" }
}
```

## When to Use This vs. `domain-module`

| Scenario | Module |
|---|---|
| Service that handles HTTP requests (API, webhook receiver) | `domain-module` |
| Service that only consumes SQS messages or runs scheduled tasks | `worker-module` |
| Service that does both (HTTP + background work) | `domain-module` — run both in one container or add a sidecar |
