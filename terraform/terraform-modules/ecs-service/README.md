# ecs-service

Wrapper around `aws_ecs_service` with sane defaults for Fargate. Circuit breaker with rollback is on by default. `force_new_deployment` is on by default so image updates always trigger a redeployment.

## Resources Created

- `aws_ecs_service`

## Key Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `name` | yes | — | Service name |
| `cluster` | no | `null` | ECS cluster ARN |
| `task_definition` | no | `null` | Task definition ARN or `family:revision` |
| `desired_count` | no | `1` | Number of running tasks |
| `launch_type` | no | `FARGATE` | `EC2`, `FARGATE`, or `EXTERNAL` |
| `network_configuration` | no | `null` | `{subnets, security_groups, assign_public_ip}` |
| `load_balancer` | no | `null` | `{container_name, container_port, target_group_arn}` |
| `deployment_circuit_breaker` | no | `{enable=true, rollback=true}` | Automatic rollback on deploy failure |
| `enable_execute_command` | no | `false` | Enable ECS Exec (interactive debugging) |
| `force_new_deployment` | no | `true` | Force redeployment on every apply |
| `deployment_minimum_healthy_percent` | no | `100` | Min healthy tasks during deploy |
| `deployment_maximum_percent` | no | `200` | Max tasks during deploy |
| `health_check_grace_period_seconds` | no | `60` | Grace period for ALB health checks after task start |
| `availability_zone_rebalancing` | no | `ENABLED` | Auto-rebalance tasks across AZs |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `name` | Service name |
| `id` | Service ID |

## Example

```hcl
module "ecs_service" {
  source = "../terraform-modules/ecs-service"

  name            = "my-service-dev"
  cluster         = module.ecs_cluster.arn
  task_definition = module.ecs_task.arn
  desired_count   = 2

  launch_type = "FARGATE"

  network_configuration = {
    subnets          = data.aws_subnets.private.ids
    security_groups  = [aws_security_group.ecs.id]
    assign_public_ip = false
  }

  load_balancer = {
    target_group_arn = module.target_group.arn
    container_name   = "my-service"
    container_port   = 8080
  }

  tags = { Environment = "dev" }
}
```

## Notes

- `deployment_minimum_healthy_percent = 100` means at least all desired tasks must stay healthy during a rolling deploy. With `desired_count = 1`, this blocks rolling updates — set to `0` or increase `desired_count` if you need zero-downtime single-task deployments on Fargate (Fargate uses replacement deployments, so this works correctly).
- ECS Exec requires the task role to have `ssmmessages:*` permissions — wired automatically when using `domain-module` or `worker-module`.
