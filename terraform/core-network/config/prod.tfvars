project_name         = "REPLACE_WITH_PROJECT_NAME"
environment          = "prod"
aws_region           = "us-east-1"
vpc_cidr             = "10.3.0.0/16"
az_count             = 3
public_subnet_cidrs  = ["10.3.0.0/24", "10.3.1.0/24", "10.3.2.0/24"]
private_subnet_cidrs = ["10.3.10.0/24", "10.3.11.0/24", "10.3.12.0/24"]
single_nat_gateway   = false
