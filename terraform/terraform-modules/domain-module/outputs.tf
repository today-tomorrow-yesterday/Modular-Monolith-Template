output "ecs_service_name" {
  description = "Name of the ECS service"
  value       = module.ecs_service.name
}

output "ecs_service_id" {
  description = "ID of the ECS service"
  value       = module.ecs_service.id
}

output "log_group_name" {
  description = "Name of the CloudWatch log group for this service"
  value       = aws_cloudwatch_log_group.this.name
}

output "load_balancer_dns_name" {
  description = "DNS name of the Application Load Balancer"
  value       = module.alb.load_balancer.dns_name
}

output "route53_fqdn" {
  description = "Fully-qualified domain name of the Route53 record (null when create_route53_record is false)"
  value       = var.create_route53_record ? aws_route53_record.this[0].fqdn : null
}

output "target_group_arn" {
  description = "ARN of the ALB target group"
  value       = module.target_group.arn
}

output "alb_security_group_id" {
  description = "ID of the ALB security group"
  value       = aws_security_group.alb.id
}

output "ecs_security_group_id" {
  description = "ID of the ECS tasks security group"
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
