# core-network — VPC and Networking

Creates all VPC networking per environment. Every ECS task, RDS instance, and ALB in that environment lives inside this VPC.

## Resources Created

| Resource | Description |
|---|---|
| `aws_vpc` | VPC tagged `Name = {project}-{env}` |
| `aws_subnet` (public × N) | One per AZ — tagged `Tier = public`. ALBs attach here. |
| `aws_subnet` (private × N) | One per AZ — tagged `Tier = private`. ECS tasks and RDS attach here. |
| `aws_internet_gateway` | Internet access for public subnets |
| `aws_eip` + `aws_nat_gateway` | Outbound internet for private subnets. 1 shared in non-prod, 1 per AZ in prod. |
| `aws_route_table` + associations | Separate public and private routing |

## Dependencies

- `core-shared/` must be applied first (creates the deploy IAM role used by the pipeline)

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `project_name` | yes | — | Resource name prefix |
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `vpc_cidr` | yes | — | CIDR block for the VPC (e.g. `10.0.0.0/16`) |
| `public_subnet_cidrs` | yes | — | List of public subnet CIDRs, one per AZ |
| `private_subnet_cidrs` | yes | — | List of private subnet CIDRs, one per AZ |
| `az_count` | no | `2` | Number of availability zones to use |
| `single_nat_gateway` | no | `true` | Share one NAT gateway (dev/qua) vs. one per AZ (prod) |
| `aws_region` | no | `us-east-1` | AWS region |
| `tags` | no | `{}` | Extra resource tags |

## Outputs

| Output | Description |
|---|---|
| `vpc_id` | VPC ID |
| `vpc_cidr_block` | VPC CIDR block |
| `public_subnet_ids` | IDs of all public subnets |
| `private_subnet_ids` | IDs of all private subnets |
| `nat_gateway_ids` | IDs of NAT gateways |
| `internet_gateway_id` | ID of the Internet Gateway |

## Default CIDR Layout

| Environment | VPC CIDR | Public Subnets | Private Subnets | AZs | NAT |
|---|---|---|---|---|---|
| dev | 10.0.0.0/16 | 10.0.0.x, 10.0.1.x | 10.0.10.x, 10.0.11.x | 2 | 1 shared |
| qua | 10.2.0.0/16 | 10.2.0.x, 10.2.1.x | 10.2.10.x, 10.2.11.x | 2 | 1 shared |
| prod | 10.3.0.0/16 | 10.3.0.x – 10.3.2.x | 10.3.10.x – 10.3.12.x | 3 | 1 per AZ |

The `/24` ranges give 256 addresses per subnet. Adjust in `config/{env}.tfvars` if your project needs more.

## State

```
s3://{TF_STATE_BUCKET}/core-network/{env}/terraform.tfstate
```

## Applying

```bash
terraform init \
  -backend-config="bucket=YOUR_STATE_BUCKET" \
  -backend-config="key=core-network/dev/terraform.tfstate" \
  -backend-config="region=us-east-1" \
  -backend-config="dynamodb_table=terraform-state-lock"

terraform apply -var-file="config/dev.tfvars"
```

## Notes

- Subnets are discovered by other modules via `Name` and `Tier` tags — these tags must not be changed.
- The single NAT gateway in dev/qua saves roughly $33/month per environment vs. one per AZ. Switch `single_nat_gateway = false` in any environment where AZ-level NAT redundancy matters.
