output "service_url" {
  description = "Public HTTPS URL for the Sample Shipments service"
  value       = "https://${module.domain.route53_fqdn}"
}

output "ecs_service_name" {
  description = "Name of the ECS service"
  value       = module.domain.ecs_service_name
}

output "infrastructure_role_arn" {
  description = "ARN of the IAM role used by CI/CD to deploy this service"
  value       = module.domain.infrastructure_role_arn
}

output "sqs_queue_url" {
  description = "URL of the inbound SQS queue"
  value       = module.event_integration.queue_url
}
