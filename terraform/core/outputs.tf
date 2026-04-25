output "ecs_cluster_name" {
  description = "Name of the ECS cluster"
  value       = module.ecs_cluster.name
}

output "ecs_cluster_arn" {
  description = "ARN of the ECS cluster"
  value       = module.ecs_cluster.arn
}

output "service_log_group_names" {
  description = "Map of service name to CloudWatch log group name"
  value       = { for k, v in aws_cloudwatch_log_group.services : k => v.name }
}

output "ecr_repository_urls" {
  description = "Map of ECR repository name to URL (only populated when create_ecr_repos = true)"
  value       = { for k, v in aws_ecr_repository.services : k => v.repository_url }
}
