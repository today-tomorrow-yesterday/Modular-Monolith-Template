output "name" {
  description = "Name of the ECS cluster"
  value       = aws_ecs_cluster.this.name
}

output "arn" {
  description = "ARN of the ECS cluster"
  value       = aws_ecs_cluster.this.arn
}
