output "ecs_service_name" {
  description = "Name of the ECS worker service"
  value       = module.ecs_service.name
}

output "ecs_service_id" {
  description = "ID of the ECS worker service"
  value       = module.ecs_service.id
}

output "log_group_name" {
  description = "Name of the CloudWatch log group for this worker"
  value       = aws_cloudwatch_log_group.this.name
}

output "ecs_security_group_id" {
  description = "ID of the ECS worker security group"
  value       = aws_security_group.ecs.id
}

output "task_role_arn" {
  description = "ARN of the ECS task IAM role"
  value       = aws_iam_role.task.arn
}

output "task_execution_role_arn" {
  description = "ARN of the ECS task execution IAM role"
  value       = aws_iam_role.task_execution.arn
}

output "infrastructure_role_arn" {
  description = "ARN of the infrastructure (CI/CD) IAM role"
  value       = aws_iam_role.infrastructure.arn
}
