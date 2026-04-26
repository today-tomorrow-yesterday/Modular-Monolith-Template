locals {
  cluster_id = "${var.project_name}-${var.environment}"

  tags = merge(
    {
      Project     = var.project_name
      Environment = var.environment
      ManagedBy   = "terraform"
    },
    var.tags
  )
}

resource "aws_db_subnet_group" "this" {
  name        = local.cluster_id
  description = "Subnet group for ${local.cluster_id} Aurora cluster"
  subnet_ids  = data.aws_subnets.private.ids

  tags = local.tags
}

resource "aws_security_group" "rds" {
  name        = "${local.cluster_id}-rds"
  description = "Aurora PostgreSQL security group for ${local.cluster_id}"
  vpc_id      = data.aws_vpc.this.id

  ingress {
    description = "PostgreSQL from within VPC"
    from_port   = 5432
    to_port     = 5432
    protocol    = "tcp"
    cidr_blocks = [data.aws_vpc.this.cidr_block]
  }

  egress {
    description = "Allow all outbound"
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = merge(local.tags, { Name = "${local.cluster_id}-rds" })
}

resource "aws_rds_cluster" "this" {
  cluster_identifier = local.cluster_id
  engine             = "aurora-postgresql"
  engine_version     = var.engine_version
  database_name      = var.database_name
  master_username    = var.master_username

  # Aurora manages the master password in Secrets Manager
  manage_master_user_password = true

  db_subnet_group_name   = aws_db_subnet_group.this.name
  vpc_security_group_ids = [aws_security_group.rds.id]

  backup_retention_period      = var.backup_retention_days
  preferred_backup_window      = "03:00-04:00"
  preferred_maintenance_window = "sun:04:00-sun:05:00"

  deletion_protection       = var.deletion_protection
  skip_final_snapshot       = var.environment != "prod"
  final_snapshot_identifier = var.environment == "prod" ? "${local.cluster_id}-final" : null

  apply_immediately = var.environment != "prod"

  tags = local.tags
}

resource "aws_rds_cluster_instance" "writer" {
  identifier         = "${local.cluster_id}-writer"
  cluster_identifier = aws_rds_cluster.this.id
  instance_class     = var.instance_class
  engine             = aws_rds_cluster.this.engine
  engine_version     = aws_rds_cluster.this.engine_version

  publicly_accessible  = false
  db_subnet_group_name = aws_db_subnet_group.this.name

  performance_insights_enabled = var.environment == "prod"

  tags = merge(local.tags, { Role = "writer" })
}

resource "aws_rds_cluster_instance" "reader" {
  count = var.reader_count

  identifier         = "${local.cluster_id}-reader-${count.index + 1}"
  cluster_identifier = aws_rds_cluster.this.id
  instance_class     = var.instance_class
  engine             = aws_rds_cluster.this.engine
  engine_version     = aws_rds_cluster.this.engine_version

  publicly_accessible  = false
  db_subnet_group_name = aws_db_subnet_group.this.name

  performance_insights_enabled = true

  tags = merge(local.tags, { Role = "reader" })
}

resource "aws_appautoscaling_target" "readers" {
  count = var.reader_autoscaling_enabled ? 1 : 0

  max_capacity       = var.reader_max_capacity
  min_capacity       = var.reader_count
  resource_id        = "cluster:${aws_rds_cluster.this.cluster_identifier}"
  scalable_dimension = "rds:cluster:ReadReplicaCount"
  service_namespace  = "rds"
}

resource "aws_appautoscaling_policy" "readers" {
  count = var.reader_autoscaling_enabled ? 1 : 0

  name               = "${local.cluster_id}-reader-scaling"
  policy_type        = "TargetTrackingScaling"
  resource_id        = aws_appautoscaling_target.readers[0].resource_id
  scalable_dimension = aws_appautoscaling_target.readers[0].scalable_dimension
  service_namespace  = aws_appautoscaling_target.readers[0].service_namespace

  target_tracking_scaling_policy_configuration {
    predefined_metric_specification {
      predefined_metric_type = "RDSReaderAverageCPUUtilization"
    }
    target_value       = 70.0
    scale_in_cooldown  = 300
    scale_out_cooldown = 60
  }
}
