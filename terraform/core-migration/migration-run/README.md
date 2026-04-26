# core-migration/migration-run — EF Core Database Migrations

Runs `dotnet ef database update` for all DbContexts using a Terraform `null_resource` with a `local-exec` provisioner. Re-runs only when migration `.cs` files change — not on every apply.

## What It Does

1. Computes a SHA1 hash of every `Migrations/*.cs` file across both modules
2. Stores the hash as a `trigger` on a `null_resource` — Terraform only re-provisions when the hash changes
3. Runs `dotnet ef database update` for `OrdersDbContext` and `SampleDbContext` in sequence
4. Reads the database connection string automatically from `core-database` remote state + Secrets Manager — no credentials in `.tfvars`

## Dependencies

- `core-database/rds-cluster/` must be applied first
- `dotnet` SDK and `dotnet-ef` tool must be installed on the machine running `terraform apply`
- The solution must be built before apply (deploy pipeline does this automatically)

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `state_bucket` | yes | — | S3 bucket for Terraform remote state |
| `encryption_key` | yes | — | Base64 AES-256 key — required by the app's EF value converters. Passed as `-var` in the pipeline, never stored in tfvars. |
| `aws_region` | no | `us-east-1` | AWS region |
| `state_lock_table` | no | `terraform-state-lock` | DynamoDB lock table name |

## State

```
s3://{TF_STATE_BUCKET}/core-migration/{env}/terraform.tfstate
```

## Applying

The pipeline builds the solution first, then applies:

```bash
dotnet build ModularTemplate.Api.sln --configuration Release

terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core-migration/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply \
  -var-file="config/dev.tfvars" \
  -var="encryption_key=YOUR_ENCRYPTION_KEY" \
  -var="state_bucket=YOUR_STATE_BUCKET"
```

## Notes

- The hash trigger compares file content, not timestamps — adding a blank line does not trigger a re-run; adding a real migration does.
- Migrations run against the Aurora writer endpoint. The connection string is assembled from `core-database` outputs and the Secrets Manager secret — never hardcoded.
- Both contexts (`OrdersDbContext`, `SampleDbContext`) are migrated sequentially in a single apply. If one fails, Terraform will not mark the resource as succeeded and will retry on the next apply.
