# event-integration

Creates the full EventBridge → SQS integration for a service: a main queue, a dead-letter queue, an EventBridge rule that filters by event type (and optionally by source and environment), and a queue policy that allows EventBridge to publish.

## Resources Created

| Resource | Description |
|---|---|
| `aws_sqs_queue` (main) | Inbound queue for integration events |
| `aws_sqs_queue` (DLQ) | Dead-letter queue — receives messages after `max_receive_count` failures |
| `aws_sqs_queue_redrive_allow_policy` | Restricts DLQ redrives to the source queue only |
| `aws_sqs_queue_policy` | Grants EventBridge `sqs:SendMessage` to the main queue |
| `aws_cloudwatch_event_rule` | Filters events from the EventBridge bus |
| `aws_cloudwatch_event_target` | Routes matched events to the SQS queue |

## Variables

| Variable | Required | Default | Description |
|---|---|---|---|
| `service_name` | yes | — | Service name — used in resource names |
| `environment` | yes | — | `dev`, `qua`, or `prod` |
| `event_subscriptions` | yes | — | List of `detail-type` values to subscribe to |
| `event_source` | no | `null` | EventBridge `source` filter. `null` = no source filter. |
| `filter_by_environment` | no | `false` | Add `detail.environment` filter to the pattern |
| `event_bus_name` | no | `default` | EventBridge bus name |
| `visibility_timeout_seconds` | no | `300` | SQS message visibility timeout |
| `message_retention_seconds` | no | `1209600` | Main queue retention (14 days) |
| `dlq_message_retention_seconds` | no | `1209600` | DLQ retention (14 days) |
| `max_receive_count` | no | `5` | Receives before a message moves to the DLQ |
| `kms_key_arn` | no | `null` | KMS key for queue encryption (null = AWS-managed) |
| `tags` | no | `{}` | Resource tags |

## Outputs

| Output | Description |
|---|---|
| `queue_arn` | ARN of the main SQS queue |
| `queue_url` | URL of the main SQS queue |
| `dlq_arn` | ARN of the dead-letter queue |
| `dlq_url` | URL of the dead-letter queue |

## Event Pattern

The EventBridge rule pattern is built from the input variables:

```json
{
  "detail-type": ["ProductCreated", "ProductUpdated"],   // always present
  "source": ["modular-template"],                         // when event_source is set
  "detail": { "environment": ["dev"] }                   // when filter_by_environment = true
}
```

## Example

```hcl
module "event_integration" {
  source = "../terraform-modules/event-integration"

  service_name        = "sample-orders"
  environment         = "dev"
  event_subscriptions = ["ProductCreated", "ProductUpdated", "ProductDeleted"]
  event_source        = "modular-template"

  tags = { Environment = "dev" }
}

# Consume in domain-module:
sqs_queue_arns = [module.event_integration.queue_arn]

# Pass to container:
container_environment = {
  SQS_QUEUE_URL = module.event_integration.queue_url
}
```

## Notes

- The 300-second visibility timeout gives consumers (running at 1024 CPU units) generous time to process and delete a message before it becomes visible again. Tune this to match your slowest expected message processing time.
- The redrive allow policy ensures messages can only be moved back from the DLQ to the source queue — not to any other queue.
