# core-database/rds-cluster — Aurora PostgreSQL Cluster

Creates an Aurora PostgreSQL cluster with automated master password management, subnet group, and security group. The prod environment gets a static reader instance and CPU-based autoscaling for additional readers.

## Resources Created

| Resource | Description |
|---|---|
| `aws_rds_cluster` | Aurora PostgreSQL cluster. Master password stored in Secrets Manager automatically. |
| `aws_rds_cluster_instance` (writer) | Always-present writer instance |
| `aws_rds_cluster_instance` (reader) | Static reader instances (`reader_count`, default 0) |
| `aws_db_subnet_group` | Spans all private subnets in the VPC |
| `aws_security_group` | Allows port 5432 from within the VPC CIDR only |
| `aws_appautoscaling_target` + `aws_appautoscaling_policy` | Read replica autoscaling (prod only, triggers at 70% CPU) |

## Dependencies

- `core-network/` must be applied first (VPC and private subnets must exist)

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `project_name` | yes | — | Resource name prefix |
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `vpc_name` | yes | — | `Name` tag of the VPC (e.g. `modular-template-dev`) |
| `engine_version` | no | `16.9` | Aurora PostgreSQL engine version |
| `instance_class` | no | `db.t3.medium` | RDS instance class |
| `database_name` | no | `app` | Name of the initial database |
| `master_username` | no | `postgres` | Master database username |
| `backup_retention_days` | no | `7` | Number of days to retain automated backups |
| `deletion_protection` | no | `false` | Prevent accidental cluster deletion |
| `reader_count` | no | `0` | Number of static reader instances |
| `reader_autoscaling_enabled` | no | `false` | Enable CPU-based read replica autoscaling |
| `reader_max_capacity` | no | `3` | Maximum readers when autoscaling is enabled |
| `aws_region` | no | `us-east-1` | AWS region |
| `tags` | no | `{}` | Extra resource tags |

## Outputs

| Output | Description |
|---|---|
| `cluster_endpoint` | Writer endpoint — used for read/write connections |
| `reader_endpoint` | Load-balanced reader endpoint |
| `cluster_identifier` | Cluster identifier |
| `database_name` | Name of the initial database |
| `port` | PostgreSQL port (5432) |
| `master_user_secret_arn` | ARN of the Secrets Manager secret containing credentials — consumed by `core-migration/` and service modules |
| `security_group_id` | ID of the RDS security group |

## State

```
s3://{TF_STATE_BUCKET}/core-database/{env}/terraform.tfstate
```

## Per-Environment Config

| Environment | Instance Class | Readers | Autoscaling | Backup | Deletion Protection |
|---|---|---|---|---|---|
| dev | db.t3.medium | 0 | no | 1 day | no |
| qua | db.t3.medium | 0 | no | 7 days | no |
| prod | db.r7g.large | 1 static | yes (max 3) | 30 days | yes |

## Applying

```bash
terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core-database/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply -var-file="config/dev.tfvars"
```

## Notes

- The master password is never stored in state or tfvars. AWS generates and rotates it automatically in Secrets Manager (`manage_master_user_password = true`).
- `skip_final_snapshot = true` for all environments except `prod`. Destroying the prod cluster produces a final snapshot named `{cluster-id}-final`.
- `apply_immediately = true` for all non-prod environments. Prod uses the maintenance window to minimize downtime impact.
- The security group only allows port 5432 from within the VPC CIDR — the database is never publicly accessible.
