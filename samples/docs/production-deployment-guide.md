---
title: Production Deployment Guide
version: 2026-04
groups: [engineering]
---

> Fictional sample document for the dotnet-enterprise-rag-sample repository.

# Production Deployment Guide

## Deployment windows

Production deployments run Monday to Thursday between 09:00 and 16:00. No production deployments on Fridays, weekends or public holidays, except fixes for SEV1 or SEV2 incidents.

## Pipeline requirements

Every deployment goes through the CI/CD pipeline. Manual changes in production are not allowed. A release needs green unit and integration tests, a passing security scan and one approving code review.

## Database migrations

Database migrations must be backward compatible with the previous application version, so that a rollback does not require a database restore. Destructive changes such as dropping a column are released in a later deployment.

## Rollback

Every release must have a tested rollback plan. Roll back if error rates exceed twice the baseline for 10 minutes after the release.

## Configuration and secrets

Application secrets live in the key vault and are read with managed identity. Never put secrets in configuration files or pipeline variables in plain text.
