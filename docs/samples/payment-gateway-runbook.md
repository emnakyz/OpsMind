# Payment gateway runbook

Use this runbook when payment steps of checkout-api time out.

## Is the gateway really the problem?

Probe the gateway from outside the affected service. If at least 19 of 20 calls succeed, the gateway is healthy and the
cause is inside our own service. A common cause is that requests wait for a database connection and time out before the
payment call is sent.

## The gateway is degraded

Switch payments to the retry queue and inform the incident commander. Payments stay in the queue for up to 24 hours. Open a
ticket with the provider and attach the probe results.

## After the recovery

Drain the queue at no more than 50 payments per second. Compare the number of queued and confirmed payments before you close
the incident.
