---
title: Incident Response Runbook
version: 2026-02
groups: [engineering, security]
---

> Fictional sample document for the dotnet-enterprise-rag-sample repository.

# Incident Response Runbook

## Severity levels

- **SEV1**: customer-facing outage or confirmed data breach. Page the on-call engineer and the incident commander immediately.
- **SEV2**: major feature degraded for many customers. Page the on-call engineer within 15 minutes.
- **SEV3**: minor degradation with a workaround. Create a ticket and handle it in working hours.

## First 30 minutes

1. Acknowledge the page and open an incident channel named after the incident ID.
2. Assign an incident commander, who coordinates and does not debug.
3. Post a status update every 30 minutes until the incident is mitigated.

## Mitigation before root cause

Prefer rollback, feature-flag disable or traffic failover over a hotfix. Root cause analysis starts after customer impact is mitigated.

## Post-incident review

A blameless post-incident review is required for every SEV1 and SEV2 within 5 working days. Action items get an owner and a due date in the tracker.
