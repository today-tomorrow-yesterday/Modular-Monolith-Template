project_name          = "modular-template"
environment           = "dev"
aws_region            = "us-east-1"
service_names         = ["sample-orders", "sample-sales"]
log_retention_days    = 7
create_ecr_repos      = true
ecr_repository_names  = ["modular-api-sampleorders", "modular-api-samplesales"]
