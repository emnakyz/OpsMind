# Order queue runbook

## Growing queue

An alert fires when more than 10,000 messages wait. Check first whether the consumer of orders-api is running.

## Messages that cannot be processed

A message moves to the dead letter queue after five failed attempts and stays there for 14 days.

## Replaying messages

Fix the cause first. Then replay at no more than 20 messages per second. The consumer recognizes an order by its order number, so a
message that is delivered twice creates no second order.
