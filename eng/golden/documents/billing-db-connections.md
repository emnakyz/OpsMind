# billing-db connections

## Limits

billing-db accepts at most 80 connections. Every instance of billing-api has a pool of 20 connections, so no more than three
instances may run beside the nightly report.

## Alert

The alert fires at 60 connections in use. Look for jobs that open a connection of their own for every customer before you blame
billing-api.

## Raising the limit

Ask the database team before you raise the limit, because every connection takes memory from the query cache.
