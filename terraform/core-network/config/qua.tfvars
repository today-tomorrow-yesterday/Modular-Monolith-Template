project_name         = "REPLACE_WITH_PROJECT_NAME"
environment          = "qua"
aws_region           = "us-east-1"
vpc_cidr             = "10.2.0.0/16"
az_count             = 2
public_subnet_cidrs  = ["10.2.0.0/24", "10.2.1.0/24"]
private_subnet_cidrs = ["10.2.10.0/24", "10.2.11.0/24"]
single_nat_gateway   = true
