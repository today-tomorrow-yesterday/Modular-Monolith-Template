locals {
  event_pattern = jsonencode(merge(
    { "detail-type" = var.event_subscriptions },
    var.event_source != null ? { source = [var.event_source] } : {},
    var.filter_by_environment ? { detail = { environment = [var.environment] } } : {}
  ))
}

resource "aws_sqs_queue" "dlq" {
  name                      = "${var.service_name}-${var.environment}-dlq"
  message_retention_seconds = var.dlq_message_retention_seconds
  kms_master_key_id         = var.kms_key_arn

  tags = var.tags
}

resource "aws_sqs_queue_redrive_allow_policy" "dlq" {
  queue_url = aws_sqs_queue.dlq.id

  redrive_allow_policy = jsonencode({
    redrivePermission = "byQueue"
    sourceQueueArns   = [aws_sqs_queue.this.arn]
  })
}

resource "aws_sqs_queue" "this" {
  name                       = "${var.service_name}-${var.environment}"
  message_retention_seconds  = var.message_retention_seconds
  visibility_timeout_seconds = var.visibility_timeout_seconds
  kms_master_key_id          = var.kms_key_arn

  redrive_policy = jsonencode({
    deadLetterTargetArn = aws_sqs_queue.dlq.arn
    maxReceiveCount     = var.max_receive_count
  })

  tags = var.tags
}

resource "aws_sqs_queue_policy" "this" {
  queue_url = aws_sqs_queue.this.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid    = "AllowEventBridgeToSendMessages"
        Effect = "Allow"
        Principal = {
          Service = "events.amazonaws.com"
        }
        Action   = "sqs:SendMessage"
        Resource = aws_sqs_queue.this.arn
        Condition = {
          ArnEquals = {
            "aws:SourceArn" = aws_cloudwatch_event_rule.this.arn
          }
        }
      }
    ]
  })
}

resource "aws_cloudwatch_event_rule" "this" {
  name           = "${var.service_name}-${var.environment}"
  event_bus_name = var.event_bus_name
  event_pattern  = local.event_pattern

  tags = var.tags
}

resource "aws_cloudwatch_event_target" "this" {
  rule           = aws_cloudwatch_event_rule.this.name
  event_bus_name = var.event_bus_name
  target_id      = "${var.service_name}-${var.environment}-target"
  arn            = aws_sqs_queue.this.arn

  # If EventBridge fails to deliver to SQS (permissions, queue unavailable),
  # route to the DLQ instead of silently dropping the event.
  dead_letter_config {
    arn = aws_sqs_queue.dlq.arn
  }
}
