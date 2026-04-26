# load-balancer-listener

Wrapper around `aws_lb_listener` supporting `forward`, `redirect`, and `fixed-response` default actions. HTTPS listeners default to TLS 1.3 (`ELBSecurityPolicy-TLS13-1-2-2021-06`).

## Resources Created

- `aws_lb_listener`

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `load_balancer_arn` | yes | — | ARN of the parent load balancer |
| `port` | yes | — | Listener port |
| `protocol` | yes | — | `HTTP` or `HTTPS` |
| `certificate_arn` | no | `null` | ACM certificate ARN (required for HTTPS) |
| `ssl_policy` | no | `ELBSecurityPolicy-TLS13-1-2-2021-06` | SSL security policy |
| `default_action` | yes | — | Action object — see examples below |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `arn` | Listener ARN |
| `id` | Listener ID |

## Examples

**HTTPS forward:**
```hcl
module "https_listener" {
  source = "../terraform-modules/load-balancer-listener"

  load_balancer_arn = module.alb.load_balancer.arn
  port              = 443
  protocol          = "HTTPS"
  certificate_arn   = data.aws_acm_certificate.this.arn

  default_action = {
    type             = "forward"
    target_group_arn = module.target_group.arn
  }
}
```

**HTTP → HTTPS redirect:**
```hcl
module "http_redirect" {
  source = "../terraform-modules/load-balancer-listener"

  load_balancer_arn = module.alb.load_balancer.arn
  port              = 80
  protocol          = "HTTP"

  default_action = {
    type = "redirect"
    redirect = {
      port        = "443"
      protocol    = "HTTPS"
      status_code = "HTTP_301"
    }
  }
}
```

**Fixed response (maintenance page):**
```hcl
default_action = {
  type = "fixed-response"
  fixed_response = {
    content_type = "text/plain"
    message_body = "Maintenance in progress"
    status_code  = "503"
  }
}
```
