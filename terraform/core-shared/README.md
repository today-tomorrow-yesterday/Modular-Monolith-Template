# core-shared — Account-Level Shared Infrastructure

Creates the AWS resources that are shared across all environments in a single account. Applied **once per account**, not per environment. `bootstrap.sh` runs this automatically on first setup.

## Resources Created

| Resource | Description |
|---|---|
| `aws_route53_zone` | Hosted zone for your base domain |
| `aws_acm_certificate` | Wildcard TLS cert (`*.domain` + apex) with DNS validation |
| `aws_route53_record` | DNS CNAME records that auto-validate the ACM certificate |
| `aws_acm_certificate_validation` | Waits until the certificate reaches ISSUED state |
| `aws_iam_openid_connect_provider` | GitHub Actions OIDC trust provider |
| `aws_iam_role` | Deploy role assumed by GitHub Actions via OIDC (AdministratorAccess) |

## Dependencies

None. This is the first module applied.

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `project_name` | yes | — | Resource name prefix |
| `domain` | yes | — | Base domain (e.g. `example.com`) |
| `github_org` | yes | — | GitHub organization name |
| `github_repo` | yes | — | GitHub repository name |
| `aws_region` | no | `us-east-1` | AWS region |
| `tags` | no | `{}` | Extra resource tags |

## Outputs

| Output | Description |
|---|---|
| `zone_id` | Route53 hosted zone ID |
| `nameservers` | List of NS records — point your registrar here |
| `certificate_arn` | ARN of the validated wildcard ACM certificate |
| `oidc_provider_arn` | ARN of the GitHub OIDC provider |
| `github_actions_role_arn` | ARN of the IAM deploy role — stored as `AWS_DEPLOY_ROLE_ARN` GitHub variable |

## State

```
s3://{TF_STATE_BUCKET}/core-shared/terraform.tfstate
```

No environment prefix — this state is shared.

## Applying

`bootstrap.sh` runs this automatically. To apply manually:

```bash
terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core-shared/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply -var-file="config/main.tfvars"
```

After applying, update your domain registrar's nameservers to the values in the `nameservers` output.

## Notes

- The ACM certificate uses DNS validation via Route53 — validation is fully automated.
- The GitHub Actions IAM role has `AdministratorAccess` — intentionally broad to cover all Terraform resources. Scope it down once you know your full resource set.
- The OIDC trust is scoped to `repo:{github_org}/{github_repo}:*` — only your specific repository can assume the role.
