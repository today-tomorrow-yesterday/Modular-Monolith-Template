module "event_integration" {
  source = "../terraform-modules/event-integration"

  service_name        = "sample-shipments"
  environment         = var.environment
  event_bus_name      = data.terraform_remote_state.core.outputs.event_bus_name
  event_subscriptions = var.event_subscriptions
  event_source        = var.event_source

  tags = local.tags
}

module "domain" {
  source = "../terraform-modules/domain-module"

  service_name = "sample-shipments"
  environment  = var.environment

  vpc_name           = var.vpc_name
  certificate_domain = var.certificate_domain
  hosted_zone_name   = var.hosted_zone_name
  dns_subdomain      = "sample-shipments-${var.environment}"

  ecs_cluster_arn = data.terraform_remote_state.core.outputs.ecs_cluster_arn

  container_image   = var.container_image
  container_port    = 8080
  cpu               = var.cpu
  memory            = var.memory
  desired_count     = var.desired_count
  health_check_path = "/health"
  log_retention_days = var.log_retention_days

  container_environment = {
    ASPNETCORE_ENVIRONMENT            = var.environment == "prod" ? "Production" : "Development"
    Messaging__EmbConsumer__QueueName = module.event_integration.queue_name
    Messaging__EmbProducer__EventBus  = data.terraform_remote_state.core.outputs.event_bus_name
    AWS_ACCOUNT_ID                    = data.aws_caller_identity.current.account_id
    AWS_DEFAULT_REGION                = data.aws_region.current.name
  }

  container_secrets = [
    {
      name      = "ConnectionStrings__Database"
      valueFrom = aws_secretsmanager_secret.db_connection.arn
    }
  ]

  sqs_queue_arns = [module.event_integration.queue_arn]
  event_bus_arns = [local.event_bus_arn]

  github_oidc_provider_arn = var.github_oidc_provider_arn
  github_org               = var.github_org
  github_repo              = var.github_repo

  tags = local.tags
}
