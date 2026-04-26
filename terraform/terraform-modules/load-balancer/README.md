# load-balancer

Wrapper around `aws_lb`. Defaults to an internet-facing Application Load Balancer with HTTP/2, invalid header dropping, and defensive desync mitigation. Optionally attaches a WAF Web ACL.

## Resources Created

- `aws_lb`
- `aws_wafv2_web_acl_association` (when `web_acl_arn` is provided)

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `name` | yes* | — | Load balancer name (max 32 chars). Use `name` or `name_prefix`, not both. |
| `name_prefix` | no | `null` | Name prefix (AWS appends a random suffix) |
| `subnets` | yes | — | Subnet IDs to attach to |
| `security_groups` | no | `null` | Security group IDs (application LB only) |
| `internal` | no | `false` | Internal vs. internet-facing |
| `load_balancer_type` | no | `application` | `application`, `network`, or `gateway` |
| `idle_timeout` | no | `60` | Connection idle timeout in seconds |
| `enable_deletion_protection` | no | `false` | Prevent deletion via AWS API |
| `drop_invalid_header_fields` | no | `true` | Drop requests with invalid HTTP headers |
| `enable_http2` | no | `true` | Enable HTTP/2 |
| `web_acl_arn` | no | `null` | WAF Web ACL ARN to associate |
| `access_logs` | no | `{}` | S3 access log configuration |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `load_balancer` | Object with `id`, `arn`, `dns_name`, `arn_suffix`, `zone_id` |

## Example

```hcl
module "alb" {
  source = "../terraform-modules/load-balancer"

  name            = "my-service-dev"
  subnets         = data.aws_subnets.public.ids
  security_groups = [aws_security_group.alb.id]
  internal        = false

  tags = { Environment = "dev" }
}

# Access individual properties:
# module.alb.load_balancer.arn
# module.alb.load_balancer.dns_name
# module.alb.load_balancer.zone_id
```
