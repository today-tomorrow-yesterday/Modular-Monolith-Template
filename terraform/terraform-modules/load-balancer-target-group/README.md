# load-balancer-target-group

Wrapper around `aws_lb_target_group` with optional static target attachments. Uses `create_before_destroy` to prevent downtime during target group replacements.

## Resources Created

- `aws_lb_target_group`
- `aws_lb_target_group_attachment` (one per entry in `targets`)

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `name` | yes* | — | Target group name. Use `name` or `name_prefix`, not both. |
| `name_prefix` | no | `null` | Name prefix (AWS appends a random suffix) |
| `vpc_id` | yes | — | VPC ID |
| `port` | yes | — | Port targets receive traffic on |
| `protocol` | yes | — | `HTTP` or `HTTPS` |
| `target_type` | yes | — | `ip`, `instance`, `lambda`, or `alb` |
| `health_check` | no | `null` | Health check configuration object |
| `stickiness` | no | `null` | Session stickiness configuration |
| `deregistration_delay` | no | `null` | Seconds before deregistered targets go unused |
| `targets` | no | `{}` | Map of static target attachments |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `arn` | Target group ARN |
| `arn_suffix` | ARN suffix for CloudWatch metrics |
| `name` | Target group name |

## Example

```hcl
module "target_group" {
  source = "../terraform-modules/load-balancer-target-group"

  name        = "my-service-dev"
  port        = 8080
  protocol    = "HTTP"
  target_type = "ip"
  vpc_id      = data.aws_vpc.this.id

  health_check = {
    enabled             = true
    path                = "/health"
    port                = "traffic-port"
    protocol            = "HTTP"
    healthy_threshold   = 3
    unhealthy_threshold = 3
    timeout             = 5
    interval            = 30
    matcher             = "200-399"
  }

  tags = { Environment = "dev" }
}
```
