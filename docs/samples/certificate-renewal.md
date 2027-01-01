# Certificate renewal

## Automatic renewal

A scheduled job on edge-gateway-1 renews TLS certificates 30 days before they expire. The job writes its result to the
monitoring system every night.

## The job was disabled

Maintenance sometimes disables the job and nobody turns it on again. Partners then see handshake errors on the day the
certificate expires. Enable the job, run it once by hand, and check the new expiry date.

## Who is informed

The platform engineer informs partners at least seven days before a certificate authority changes.
