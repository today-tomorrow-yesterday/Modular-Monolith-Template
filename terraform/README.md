# Terraform — AWS Infrastructure

This directory contains the complete AWS infrastructure for the Modular Monolith template, built with Terraform. It deploys two ECS Fargate services (`sample-orders` and `sample-sales`) backed by Aurora PostgreSQL, wired together via EventBridge and SQS, served through an Application Load Balancer with HTTPS, and managed by a manual GitHub Actions pipeline.

---

## Directory Structure

```
terraform/
├── terraform-modules/              # Reusable child modules (no state of their own)
│   ├── ecs-cluster/                # aws_ecs_cluster
│   ├── ecs-container-definition/   # Builds the container definition JSON map
│   ├── ecs-task/                   # aws_ecs_task_definition
│   ├── ecs-service/                # aws_ecs_service (circuit breaker on by default)
│   ├── load-balancer/              # aws_lb
│   ├── load-balancer-listener/     # aws_lb_listener (forward / redirect / fixed-response)
│   ├── load-balancer-target-group/ # aws_lb_target_group + optional attachments
│   ├── event-integration/          # SQS queue + DLQ + EventBridge rule + target
│   └── domain-module/              # Composes all of the above into a single service
│
├── core/                           # Shared cluster infrastructure
├── core-database/
│   └── rds-cluster/                # Aurora PostgreSQL cluster
├── core-migration/
│   └── migration-run/              # EF Core database migrations
├── sample-orders/                  # SampleOrders service deployment
└── sample-sales/                   # SampleSales service deployment
```

Each root module (`core/`, `core-database/`, `core-migration/`, `sample-orders/`, `sample-sales/`) has its own Terraform state and a `config/` directory with per-environment variable files:

```
config/
├── dev.tfvars
├── itg.tfvars
├── qua.tfvars
└── pro.tfvars
```

---

## What Each Root Module Creates

### `core/`

| Resource | Description |
|---|---|
| `aws_ecs_cluster` | ECS cluster (`modular-template-{env}`). Container Insights enabled in pro. |
| `aws_ecr_repository` | ECR repos for each service (`modular-api-sampleorders`, `modular-api-samplesales`). Created once — set `create_ecr_repos = true` in dev.tfvars only. |
| `aws_cloudwatch_log_group` | One log group per service (`/ecs/modular-template-{env}/{service}`). |

### `core-database/rds-cluster/`

| Resource | Description |
|---|---|
| `aws_rds_cluster` | Aurora PostgreSQL cluster. Master password auto-managed by AWS in Secrets Manager (`manage_master_user_password = true`). |
| `aws_rds_cluster_instance` | Writer instance. Pro environment also gets a static reader. |
| `aws_db_subnet_group` | Spans all private subnets in the VPC. |
| `aws_security_group` | Allows port 5432 from within the VPC CIDR. |
| `aws_appautoscaling_*` | Read replica autoscaling in pro (scales to 3 readers at 70% CPU). |

Instance sizes by environment:

| Environment | Instance Class | Readers | Backup Retention |
|---|---|---|---|
| dev | db.t3.medium | 0 | 1 day |
| itg | db.t3.medium | 0 | 7 days |
| qua | db.t3.medium | 0 | 7 days |
| pro | db.r7g.large | 1 + autoscaling | 30 days |

### `core-migration/migration-run/`

Runs `dotnet ef database update` for both `OrdersDbContext` and `SampleDbContext` via a Terraform `null_resource` with a `local-exec` provisioner. Re-runs only when migration `.cs` files change (content-hashed trigger — not `timestamp()`).

Reads the database connection string automatically from the `core-database` remote state and Secrets Manager — no credentials are stored in `.tfvars`.

### `sample-orders/` and `sample-sales/`

Each module calls `domain-module` and `event-integration`, pulling cross-stack values (cluster ARN, log group name, DB endpoint + credentials) via `terraform_remote_state`.

---

## What `domain-module` Provisions Per Service

`domain-module` is the main composition module. Every call to it creates:

```
Internet
    │
    ▼
ALB (port 80 → 301 redirect)
ALB (port 443 HTTPS, TLS 1.3)
    │
    ▼
Target Group (ip, HTTP)
    │
    ▼
ECS Fargate Service
    │  ├── Task Definition (awsvpc networking)
    │  ├── Deployment circuit breaker (rollback enabled)
    │  ├── AZ rebalancing enabled
    │  └── Min healthy percent = 100%
    │
Route53 A alias → ALB
```

**IAM roles created per service:**

| Role | Purpose |
|---|---|
| `{service}-{env}-service` | Allows ECS to register/deregister targets with the ALB |
| `{service}-{env}-task-execution` | Allows ECS to pull images from ECR, write logs, read secrets |
| `{service}-{env}-task` | Runtime permissions — SQS consume, EventBridge publish |
| `{service}-{env}-infrastructure` | Used by CI/CD to deploy (supports GitHub Actions OIDC or static ARN trust) |

**Security groups created per service:**

| Group | Inbound | Outbound |
|---|---|---|
| `{service}-{env}-alb` | 443, 80 from 0.0.0.0/0 | Container port → VPC CIDR |
| `{service}-{env}-ecs` | Container port from ALB SG | All (for ECR, Secrets Manager, EventBridge) |

---

## What `event-integration` Provisions Per Service

| Resource | Description |
|---|---|
| `aws_sqs_queue` | Main inbound queue for integration events |
| `aws_sqs_queue` (DLQ) | Dead-letter queue (max 5 receives before redirect) |
| `aws_sqs_queue_policy` | Allows EventBridge to publish to the queue |
| `aws_cloudwatch_event_rule` | Filters events on `detail-type` from the EventBridge bus |
| `aws_cloudwatch_event_target` | Routes matched events to the SQS queue |

**Default event patterns:**

- `sample-orders` listens for: `ProductCreated`, `ProductUpdated`, `ProductDeleted`
- `sample-sales` listens for: `OrderCreated`, `OrderUpdated`, `OrderCancelled`

---

## Prerequisites

These resources must exist before running `terraform apply` for the first time. They are **not** created by this Terraform.

### AWS

| Prerequisite | Notes |
|---|---|
| S3 bucket for Terraform state | Any name; set as `TF_STATE_BUCKET` in GitHub variables |
| DynamoDB table for state locking | Default name: `terraform-state-lock`; partition key must be `LockID` (String) |
| VPC per environment | Must be tagged `Name = modular-template-{env}` |
| Public subnets | Must be tagged `Tier = public` (used for ALB) |
| Private subnets | Must be tagged `Tier = private` (used for ECS tasks and RDS) |
| ACM wildcard certificate | e.g. `*.yourdomain.com` in the same region |
| Route53 hosted zone | e.g. `yourdomain.com` |

### GitHub

**Secrets** (Settings → Secrets and variables → Actions):

| Secret | Value |
|---|---|
| `AWS_ACCESS_KEY_ID` | IAM user or role access key |
| `AWS_SECRET_ACCESS_KEY` | IAM user or role secret key |
| `AWS_REGION` | e.g. `us-east-1` |
| `ENCRYPTION_KEY` | Base64-encoded AES-256 key for the app's encrypted columns |

**Variables** (Settings → Secrets and variables → Actions → Variables):

| Variable | Value |
|---|---|
| `TF_STATE_BUCKET` | Name of the S3 bucket for Terraform state |
| `TF_STATE_LOCK_TABLE` | DynamoDB table name (defaults to `terraform-state-lock`) |
| `ECR_REGISTRY` | Full ECR registry URL, e.g. `123456789012.dkr.ecr.us-east-1.amazonaws.com` |

---

## Configuration — Fill in the Placeholders

Every `config/*.tfvars` file contains placeholders that must be replaced before deploying:

```hcl
state_bucket       = "REPLACE_WITH_YOUR_TF_STATE_BUCKET"
certificate_domain = "*.REPLACE_WITH_YOUR_DOMAIN.com"
hosted_zone_name   = "REPLACE_WITH_YOUR_DOMAIN.com"
vpc_name           = "modular-template-dev"        # adjust per environment
container_image    = "REPLACE_WITH_ECR_ACCOUNT_ID.dkr.ecr.us-east-1.amazonaws.com/..."
github_org         = "REPLACE_WITH_GITHUB_ORG"
github_repo        = "REPLACE_WITH_GITHUB_REPO"
```

---

## Deploying

Both workflows are manual (`workflow_dispatch`) — nothing runs automatically.

### Deploy order (first time)

Modules must be applied in dependency order:

```
1. core/                          (creates ECS cluster and ECR repos)
2. core-database/rds-cluster/     (creates Aurora cluster)
3. core-migration/migration-run/  (runs EF Core migrations)
4. sample-orders/                 (parallel)
4. sample-sales/                  (parallel)
```

### Via GitHub Actions

Go to **Actions → Deploy → Run workflow**, select the environment, and optionally provide an image SHA (leave blank to use `:latest`).

The pipeline runs all five stages automatically in the correct order.

### Locally

```bash
cd terraform/core

terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply -var-file="config/dev.tfvars"
```

Repeat for each module in the order listed above.

---

## Terraform State Layout

Each module stores its state separately in S3:

```
s3://YOUR_STATE_BUCKET/
├── core/dev/terraform.tfstate
├── core/itg/terraform.tfstate
├── core/qua/terraform.tfstate
├── core/pro/terraform.tfstate
├── core-database/dev/terraform.tfstate
├── core-database/itg/terraform.tfstate
├── ...
├── core-migration/dev/terraform.tfstate
├── ...
├── sample-orders/dev/terraform.tfstate
├── ...
└── sample-sales/pro/terraform.tfstate
```

`sample-orders` and `sample-sales` read outputs from `core` and `core-database` via `terraform_remote_state` data sources — no manual output passing required.

---

## Provider Versions

| Provider | Version |
|---|---|
| `hashicorp/aws` | `~> 6.0` |
| `hashicorp/null` | `~> 3.0` (core-migration only) |
| Terraform CLI | `>= 1.5` |
