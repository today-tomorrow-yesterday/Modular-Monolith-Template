output "arn" {
  description = "ARN of the ECS task definition"
  value       = aws_ecs_task_definition.this.arn
}

output "family" {
  description = "Family of the ECS task definition"
  value       = aws_ecs_task_definition.this.family
}

output "revision" {
  description = "Revision of the ECS task definition"
  value       = aws_ecs_task_definition.this.revision
}
