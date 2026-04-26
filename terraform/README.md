# Terraform — AWS Infrastructure

This directory contains the complete AWS infrastructure for the Modular Monolith template, built with Terraform. It deploys two ECS Fargate services (`sample-orders` and `sample-sales`) backed by Aurora PostgreSQL, wired together via EventBridge and SQS, served through an Application Load Balancer with HTTPS, and managed by a manual GitHub Actions pipeline. Running `bootstrap.sh` once is the only human step required — everything after that is fully automated.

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
│   ├── domain-module/              # Composes ALB + ECS service into a full HTTP service
│   └── worker-module/              # ECS service with no ALB (background job / consumer)
│
├── core-shared/                    # Route53 zone, ACM cert, GitHub OIDC — applied once per account
├── core-network/                   # VPC, subnets, NAT gateways — per environment
├── core/                           # ECS cluster, ECR repos — per environment
├── core-database/
│   └── rds-cluster/                # Aurora PostgreSQL cluster
├── core-migration/
│   └── migration-run/              # EF Core database migrations
├── sample-orders/                  # SampleOrders service deployment
├── sample-sales/                   # SampleSales service deployment
└── bootstrap.sh                    # One-time local setup script
```

Root modules have their own Terraform state. Most have a `config/` directory with per-environment variable files:

```
config/
├── dev.tfvars
├── qua.tfvars
└── prod.tfvars
```

`core-shared/` is the exception — it applies once per account and uses `config/main.tfvars`.

---

## What Each Root Module Creates

### `core-shared/`

Applied **once per AWS account** — not per environment. `bootstrap.sh` runs this locally.

| Resource | Description |
|---|---|
| `aws_route53_zone` | Hosted zone for your domain |
| `aws_acm_certificate` | Wildcard cert (`*.yourdomain.com`) with DNS validation |
| `aws_route53_record` (validation) | DNS records that auto-validate the ACM cert |
| `aws_iam_openid_connect_provider` | GitHub Actions OIDC provider |
| `aws_iam_role` | Deploy role GitHub Actions assumes (AdministratorAccess) |

Outputs the Route53 nameservers you need to set at your domain registrar — the one human step remaining after bootstrap.

### `core-network/`

Applied **per environment**. Creates all VPC networking.

| Resource | Description |
|---|---|
| `aws_vpc` | VPC tagged `Name = {project}-{env}` |
| `aws_subnet` (public) | Public subnets tagged `Tier = public` (one per AZ) |
| `aws_subnet` (private) | Private subnets tagged `Tier = private` (one per AZ) |
| `aws_internet_gateway` | Internet gateway for public subnets |
| `aws_eip` + `aws_nat_gateway` | One NAT per AZ in prod; one shared NAT in dev/qua |
| `aws_route_table` + associations | Public and private routing |

### `core/`

| Resource | Description |
|---|---|
| `aws_ecs_cluster` | ECS cluster (`modular-template-{env}`). Container Insights enabled in prod. |
| `aws_ecr_repository` | ECR repos for each service (`modular-api-sampleorders`, `modular-api-samplesales`). Created once — set `create_ecr_repos = true` in dev.tfvars only. |
| `aws_cloudwatch_log_group` | Exec log group for ECS Exec sessions (`/aws/ecs/modular-template-{env}/exec`). |

### `core-database/rds-cluster/`

| Resource | Description |
|---|---|
| `aws_rds_cluster` | Aurora PostgreSQL 16.9 cluster. Master password auto-managed by AWS in Secrets Manager (`manage_master_user_password = true`). |
| `aws_rds_cluster_instance` | Writer instance. Prod environment also gets a static reader. |
| `aws_db_subnet_group` | Spans all private subnets in the VPC. |
| `aws_security_group` | Allows port 5432 from within the VPC CIDR. |
| `aws_appautoscaling_*` | Read replica autoscaling in prod (scales to 3 readers at 70% CPU). |

Instance sizes by environment:

| Environment | Instance Class | Readers | Backup Retention |
|---|---|---|---|
| dev | db.t3.medium | 0 | 1 day |
| qua | db.t3.medium | 0 | 7 days |
| prod | db.r7g.large | 1 + autoscaling | 30 days |

### `core-migration/migration-run/`

Runs `dotnet ef database update` for both `OrdersDbContext` and `SampleDbContext` via a Terraform `null_resource` with a `local-exec` provisioner. Re-runs only when migration `.cs` files change (content-hashed trigger — not `timestamp()`).

Reads the database connection string automatically from the `core-database` remote state and Secrets Manager — no credentials are stored in `.tfvars`.

### `sample-orders/` and `sample-sales/`

Each module calls `domain-module` and `event-integration`, pulling cross-stack values (cluster ARN, DB endpoint + credentials) via `terraform_remote_state`.

---

## What `domain-module` Provisions Per Service

`domain-module` is the main composition module for HTTP services. Every call to it creates:

```
Internet
    │
    ▼
ALB (port 80 → 301 redirect)
ALB (port 443 HTTPS, TLS 1.3)
    │
    ▼
Target Group (ip, HTTP, matcher 200-399)
    │
    ▼
ECS Fargate Service
    │  ├── Task Definition (awsvpc networking)
    │  ├── Deployment circuit breaker (rollback enabled)
    │  ├── AZ rebalancing enabled
    │  └── Min healthy percent = 100%
    │
CloudWatch Log Group (/ecs/{service}-{env})
Route53 A alias → ALB  (skipped when create_route53_record = false)
```

**IAM roles created per service:**

| Role | Purpose |
|---|---|
| `{service}-{env}-service` | Allows ECS to register/deregister targets with the ALB |
| `{service}-{env}-task-execution` | Allows ECS to pull images from ECR, write logs, read secrets/SSM |
| `{service}-{env}-task` | Runtime permissions — SQS consume, EventBridge publish, ECS Exec |
| `{service}-{env}-infrastructure` | Used by CI/CD to deploy (supports GitHub Actions OIDC or static ARN trust) |

**Security groups created per service:**

| Group | Inbound | Outbound |
|---|---|---|
| `{service}-{env}-alb` | 443, 80 from 0.0.0.0/0 | Container port → VPC CIDR |
| `{service}-{env}-ecs` | Container port from ALB SG | All (for ECR, Secrets Manager, EventBridge) |

**Key variables:**

| Variable | Default | Description |
|---|---|---|
| `log_retention_days` | 30 | CloudWatch log group retention |
| `create_route53_record` | true | Set false to skip DNS registration |
| `enable_execute_command` | false | Enable ECS Exec for debugging |

---

## What `worker-module` Provisions

`worker-module` is for background ECS services that consume SQS queues without serving HTTP traffic. It creates:

- CloudWatch log group
- ECS security group (egress only — no ALB ingress)
- ECS Fargate service (no load balancer, no Route53)
- Task execution role, task role, infrastructure role (same IAM policy structure as domain-module)

Use this instead of `domain-module` when adding a dedicated background processor, scheduled job runner, or event consumer.

---

## What `event-integration` Provisions Per Service

| Resource | Description |
|---|---|
| `aws_sqs_queue` | Main inbound queue for integration events (visibility timeout 300s) |
| `aws_sqs_queue` (DLQ) | Dead-letter queue (max 5 receives before redirect) |
| `aws_sqs_queue_redrive_allow_policy` | Restricts DLQ redrives to the source queue only |
| `aws_sqs_queue_policy` | Allows EventBridge to publish to the queue |
| `aws_cloudwatch_event_rule` | Filters events on `detail-type` (and optionally `source` and `environment`) |
| `aws_cloudwatch_event_target` | Routes matched events to the SQS queue |

**Event subscription variables:**

| Variable | Description |
|---|---|
| `event_subscriptions` | List of `detail-type` values to subscribe to |
| `event_source` | EventBridge source filter (null = no source filter) |
| `filter_by_environment` | Adds `detail.environment` filter when true |

**Default subscriptions:**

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

## Bootstrap a New Project

Run the interactive bootstrap script once, from your local machine:

```bash
cd terraform
chmod +x bootstrap.sh
./bootstrap.sh
```

**Prerequisites:** `aws` CLI (admin credentials), `gh` CLI (authenticated), `terraform` >= 1.5.

The script will prompt for:
- Project name, GitHub org/repo, AWS region, AWS account ID
- Base domain name, S3 state bucket name, DynamoDB lock table name
- ENCRYPTION_KEY (or it generates one for you)

It then does everything automatically:
1. Creates the S3 state bucket and DynamoDB lock table
2. Applies `core-shared/` locally (Route53 zone, ACM cert, OIDC provider, GitHub Actions IAM role)
3. Sets all GitHub secrets and variables (`AWS_DEPLOY_ROLE_ARN`, `TF_STATE_BUCKET`, `ECR_REGISTRY`, `ENCRYPTION_KEY`, etc.)
4. Prints the Route53 nameservers for you to set at your domain registrar

After step 4, update your registrar nameservers. Once DNS propagates, trigger the Deploy workflow — GitHub Actions handles everything from there.

---

## Configuration — Fill in the Placeholders Manually

If you prefer not to use the bootstrap script, every `config/*.tfvars` file contains placeholders:

```hcl
state_bucket        = "REPLACE_WITH_YOUR_TF_STATE_BUCKET"
certificate_domain  = "*.REPLACE_WITH_YOUR_DOMAIN.com"
hosted_zone_name    = "REPLACE_WITH_YOUR_DOMAIN.com"
container_image     = "REPLACE_WITH_ECR_ACCOUNT_ID.dkr.ecr.us-east-1.amazonaws.com/..."
github_org          = "REPLACE_WITH_GITHUB_ORG"
github_repo         = "REPLACE_WITH_GITHUB_REPO"
```

---

## Deploying

Both workflows are manual (`workflow_dispatch`) — nothing runs automatically.

### Deploy order (first time)

The pipeline enforces dependency order automatically:

```
1. core-shared/               (Route53, ACM cert, OIDC — bootstrap.sh ran this locally)
2. core-network/{env}/        (VPC, subnets, NAT gateways)
3. core/{env}/                (ECS cluster, ECR repos)
4. core-database/{env}/       (Aurora PostgreSQL)
5. core-migration/{env}/      (EF Core migrations)
6. sample-orders/{env}/       (parallel)
6. sample-sales/{env}/        (parallel)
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
├── core-shared/terraform.tfstate          ← account-level, no env prefix
├── core-network/dev/terraform.tfstate
├── core-network/qua/terraform.tfstate
├── core-network/prod/terraform.tfstate
├── core/dev/terraform.tfstate
├── core/qua/terraform.tfstate
├── core/prod/terraform.tfstate
├── core-database/dev/terraform.tfstate
├── core-database/qua/terraform.tfstate
├── core-database/prod/terraform.tfstate
├── core-migration/dev/terraform.tfstate
├── core-migration/qua/terraform.tfstate
├── core-migration/prod/terraform.tfstate
├── sample-orders/dev/terraform.tfstate
├── sample-orders/qua/terraform.tfstate
├── sample-orders/prod/terraform.tfstate
├── sample-sales/dev/terraform.tfstate
├── sample-sales/qua/terraform.tfstate
└── sample-sales/prod/terraform.tfstate
```

`sample-orders` and `sample-sales` read outputs from `core` and `core-database` via `terraform_remote_state` data sources — no manual output passing required.

---

## Provider Versions

| Provider | Version |
|---|---|
| `hashicorp/aws` | `~> 6.0` |
| `hashicorp/null` | `~> 3.0` (core-migration only) |
| Terraform CLI | `>= 1.5` |
