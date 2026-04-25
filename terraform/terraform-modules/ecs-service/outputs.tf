output "name" {
  description = "Name of the ECS service"
  value       = aws_ecs_service.this.name
}

output "id" {
  description = "ID of the ECS service"
  value       = aws_ecs_service.this.id
}

output "cluster" {
  description = "ARN of the ECS cluster the service belongs to"
  value       = aws_ecs_service.this.cluster
}
