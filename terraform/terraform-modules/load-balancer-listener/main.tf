resource "aws_lb_listener" "this" {
  load_balancer_arn = var.load_balancer_arn
  port              = var.port
  protocol          = var.protocol
  certificate_arn   = var.certificate_arn
  ssl_policy        = var.ssl_policy

  dynamic "default_action" {
    for_each = [var.default_action]
    content {
      type             = try(default_action.value.type, "forward")
      target_group_arn = contains([null, "", "forward"], try(default_action.value.type, "")) ? try(default_action.value.target_group_arn, null) : null

      dynamic "forward" {
        for_each = length(keys(try(default_action.value.forward, {}))) == 0 ? [] : [try(default_action.value.forward, {})]
        content {
          dynamic "target_group" {
            for_each = forward.value.target_groups
            content {
              arn    = try(target_group.value.arn, null)
              weight = try(target_group.value.weight, null)
            }
          }
          dynamic "stickiness" {
            for_each = length(keys(try(forward.value.stickiness, {}))) == 0 ? [] : [try(forward.value.stickiness, {})]
            content {
              enabled  = try(stickiness.value.enabled, null)
              duration = try(stickiness.value.duration, null)
            }
          }
        }
      }

      dynamic "redirect" {
        for_each = length(keys(try(default_action.value.redirect, {}))) == 0 ? [] : [try(default_action.value.redirect, {})]
        content {
          path        = try(redirect.value.path, null)
          host        = try(redirect.value.host, null)
          port        = try(redirect.value.port, null)
          protocol    = try(redirect.value.protocol, null)
          query       = try(redirect.value.query, null)
          status_code = try(redirect.value.status_code, null)
        }
      }

      dynamic "fixed_response" {
        for_each = length(keys(try(default_action.value.fixed_response, {}))) == 0 ? [] : [try(default_action.value.fixed_response, {})]
        content {
          content_type = try(fixed_response.value.content_type, null)
          message_body = try(fixed_response.value.message_body, null)
          status_code  = try(fixed_response.value.status_code, null)
        }
      }
    }
  }

  tags = var.tags
}
