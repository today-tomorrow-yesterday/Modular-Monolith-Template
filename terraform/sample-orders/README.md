# sample-orders — SampleOrders Service Deployment

Deploys the SampleOrders API service to ECS Fargate with a full ALB + HTTPS stack and wires up the EventBridge → SQS integration for inbound events from SampleSales.

## Architecture

```
Internet → ALB (HTTPS) → ECS Fargate (SampleOrders API)
                              │
                   SQS Queue ← EventBridge rule
                   (ProductCreated, ProductUpdated, ProductDeleted)
```

## Resources Created (via modules)

| Module | Resources |
|---|---|
| `domain-module` | ALB, target group, HTTPS/HTTP listeners, ECS task + service, CloudWatch log group, 4 IAM roles, 2 security groups, Route53 A record |
| `event-integration` | SQS queue + DLQ, EventBridge rule + target, queue policy |

## Dependencies

- `core/` — provides the ECS cluster ARN
- `core-database/rds-cluster/` — provides DB endpoint and Secrets Manager secret ARN

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `state_bucket` | yes | — | S3 bucket for remote state reads |
| `vpc_name` | yes | — | `Name` tag of the VPC |
| `certificate_domain` | yes | — | ACM cert domain (e.g. `*.example.com`) |
| `hosted_zone_name` | yes | — | Route53 zone (e.g. `example.com`) |
| `container_image` | yes | — | Full ECR image URI. Passed as `-var` in the pipeline. |
| `event_subscriptions` | no | `[ProductCreated, ProductUpdated, ProductDeleted]` | EventBridge detail-types to subscribe to |
| `event_source` | no | `modular-template` | EventBridge source filter |
| `cpu` | no | `512` | ECS task CPU units |
| `memory` | no | `1024` | ECS task memory in MiB |
| `desired_count` | no | `1` | Running task count |
| `log_retention_days` | no | `30` | CloudWatch log retention |
| `event_bus_name` | no | `default` | EventBridge bus name |
| `github_org` | no | `""` | GitHub org for infrastructure role OIDC trust |
| `github_repo` | no | `""` | GitHub repo for infrastructure role OIDC trust |

## Outputs

| Output | Description |
|---|---|
| `service_url` | Public HTTPS URL (`https://sample-orders-{env}.example.com`) |
| `ecs_service_name` | ECS service name |
| `infrastructure_role_arn` | CI/CD IAM role ARN |
| `sqs_queue_url` | Inbound SQS queue URL |

## State

```
s3://{TF_STATE_BUCKET}/sample-orders/{env}/terraform.tfstate
```

## Applying

```bash
terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=sample-orders/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply \
  -var-file="config/dev.tfvars" \
  -var="container_image=123456789.dkr.ecr.us-east-1.amazonaws.com/modular-api-sampleorders:latest" \
  -var="state_bucket=YOUR_STATE_BUCKET"
```

## Container Environment Variables Injected

| Variable | Source |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` in prod, `Development` otherwise |
| `DB_CONNECTION_STRING` | Assembled from `core-database` remote state + Secrets Manager |
| `SQS_QUEUE_URL` | `event-integration` module output |
| `EVENT_BUS_NAME` | `var.event_bus_name` |
