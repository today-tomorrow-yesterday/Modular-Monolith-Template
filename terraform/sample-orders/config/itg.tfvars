environment        = "itg"
aws_region         = "us-east-1"
state_bucket       = "REPLACE_WITH_YOUR_TF_STATE_BUCKET"
state_lock_table   = "terraform-state-lock"
vpc_name           = "modular-template-itg"
certificate_domain = "*.REPLACE_WITH_YOUR_DOMAIN.com"
hosted_zone_name   = "REPLACE_WITH_YOUR_DOMAIN.com"
event_bus_name     = "default"
event_pattern      = <<-EOT
  {
    "source": ["modular-template"],
    "detail-type": ["ProductCreated", "ProductUpdated", "ProductDeleted"]
  }
EOT
container_image    = "REPLACE_WITH_ECR_ACCOUNT_ID.dkr.ecr.us-east-1.amazonaws.com/modular-api-sampleorders:latest"
cpu                = 512
memory             = 1024
desired_count      = 1
github_org         = "REPLACE_WITH_GITHUB_ORG"
github_repo        = "REPLACE_WITH_GITHUB_REPO"
