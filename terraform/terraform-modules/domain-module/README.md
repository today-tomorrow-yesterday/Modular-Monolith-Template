# domain-module

Composes all the infrastructure for a public-facing HTTP service: ALB, HTTPS/HTTP listeners, target group, ECS task definition + service, CloudWatch log group, Route53 DNS record, and four IAM roles. This is the primary composition module — every HTTP service in the template uses it.

## What It Creates

```
Internet
    │
    ▼
ALB (port 80 → 301 to HTTPS)
ALB (port 443, TLS 1.3, ACM wildcard cert)
    │
    ▼
Target Group (ip, HTTP, health check 200-399)
    │
    ▼
ECS Fargate Service (awsvpc, circuit breaker + rollback)
    │
    ├── Task Definition (Linux/X86_64)
    ├── CloudWatch Log Group (/ecs/{service}-{env})
    ├── Security Group: ALB (443/80 inbound, container port outbound)
    └── Security Group: ECS (container port from ALB, all outbound)
    │
Route53 A alias → ALB DNS name
```

**IAM roles created:**

| Role | Purpose |
|---|---|
| `{service}-{env}-service` | ECS service role — ALB target registration |
| `{service}-{env}-task-execution` | Pulls images from ECR, writes logs, reads secrets + SSM params |
| `{service}-{env}-task` | Runtime — SQS consume, EventBridge publish, ECS Exec |
| `{service}-{env}-infrastructure` | CI/CD deploy role (GitHub OIDC or static ARN trust) |

## Variables

### Naming / Context

| Variable | Required | Default | Description |
|---|---|---|---|
| `service_name` | yes | — | Short service name (e.g. `sample-orders`) |
| `environment` | yes | — | `dev`, `qua`, or `prod` |

### Networking

| Variable | Required | Default | Description |
|---|---|---|---|
| `vpc_name` | yes | — | `Name` tag of the VPC |
| `internal` | no | `false` | Internal vs. internet-facing ALB |

### DNS / TLS

| Variable | Required | Default | Description |
|---|---|---|---|
| `certificate_domain` | yes | — | ACM cert domain (e.g. `*.example.com`) |
| `hosted_zone_name` | yes | — | Route53 zone (e.g. `example.com`) |
| `dns_subdomain` | yes | — | Subdomain for the A record (e.g. `sample-orders-dev`) |
| `create_route53_record` | no | `true` | Set `false` to skip DNS registration |

### ECS / Container

| Variable | Required | Default | Description |
|---|---|---|---|
| `ecs_cluster_arn` | yes | — | ECS cluster ARN |
| `container_image` | yes | — | Full ECR image URI |
| `container_port` | no | `8080` | Port the container listens on |
| `cpu` | no | `512` | Task CPU units |
| `memory` | no | `1024` | Task memory in MiB |
| `desired_count` | no | `1` | Running task count |
| `health_check_path` | no | `/health` | ALB health check path |
| `log_retention_days` | no | `30` | CloudWatch log group retention |
| `enable_execute_command` | no | `false` | Enable ECS Exec for debugging |
| `container_environment` | no | `{}` | Map of env vars injected into the container |
| `container_secrets` | no | `[]` | List of `{name, valueFrom}` Secrets Manager references |

### IAM

| Variable | Required | Default | Description |
|---|---|---|---|
| `sqs_queue_arns` | no | `[]` | Queue ARNs the task may consume |
| `event_bus_arns` | no | `[]` | Bus ARNs the task may publish to |
| `secret_arns` | no | `[]` | Specific secret ARNs (defaults to `{env}/{service}/*` pattern) |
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
| `load_balancer_dns_name` | ALB DNS name |
| `route53_fqdn` | Fully-qualified domain name of the Route53 record |
| `target_group_arn` | ALB target group ARN |
| `alb_security_group_id` | ALB security group ID |
| `ecs_security_group_id` | ECS tasks security group ID |
| `task_role_arn` | Task IAM role ARN |
| `task_execution_role_arn` | Task execution IAM role ARN |
| `infrastructure_role_arn` | Infrastructure (CI/CD) IAM role ARN |

## Example

```hcl
module "domain" {
  source = "../terraform-modules/domain-module"

  service_name = "sample-orders"
  environment  = "dev"

  vpc_name           = "my-project-dev"
  certificate_domain = "*.example.com"
  hosted_zone_name   = "example.com"
  dns_subdomain      = "sample-orders-dev"

  ecs_cluster_arn = data.terraform_remote_state.core.outputs.ecs_cluster_arn

  container_image   = "123456789.dkr.ecr.us-east-1.amazonaws.com/my-service:latest"
  container_port    = 8080
  cpu               = 512
  memory            = 1024
  desired_count     = 1
  log_retention_days = 7

  container_environment = {
    ASPNETCORE_ENVIRONMENT = "Development"
    SQS_QUEUE_URL          = module.event_integration.queue_url
  }

  sqs_queue_arns = [module.event_integration.queue_arn]
  event_bus_arns = ["arn:aws:events:us-east-1:123456789:event-bus/default"]

  github_oidc_provider_arn = "arn:aws:iam::123456789:oidc-provider/token.actions.githubusercontent.com"
  github_org               = "my-org"
  github_repo              = "my-repo"

  tags = { Environment = "dev" }
}
```

## Notes

- The infrastructure role trust falls back to a `Deny` statement when neither OIDC nor static ARNs are configured — this keeps the policy syntactically valid while preventing any assumption until you configure a principal.
- SSM `GetParameters` is included in the task execution role for `{env}/{service}/*` — use this for non-sensitive config that doesn't warrant Secrets Manager.
- ECS Exec (`ssmmessages:*`) is always included in the task role regardless of `enable_execute_command`, so you can toggle it without replacing the role.
