# Architecture Decision Records

This directory contains Architecture Decision Records (ADRs) for this project. ADRs document significant architectural decisions — what was decided, why, and what trade-offs were accepted.

## Index

| ADR | Title | Status |
|-----|-------|--------|
| [0001](0001-adopt-modular-monolith-architecture.md) | Adopt Modular Monolith Architecture | Accepted |
| [0002](0002-unified-module-messaging.md) | Own the messaging and idempotency lifecycle per module | Accepted design |

## When to Create an ADR

Create an ADR when a decision affects:

- Project structure or overall architecture
- Technology choices or dependencies
- API contracts or data model design
- Non-functional requirements (performance, security, scalability)
- Development workflows or processes

## Template

```markdown
# [NUMBER]. [TITLE]

Date: YYYY-MM-DD

## Status

[Proposed | Accepted | Deprecated | Superseded by ADR-XXXX]

## Context

What is the issue we are facing? What forces are at play (technical, political,
social, project constraints)? Present facts neutrally without bias.

## Decision

We will [DECISION IN ACTIVE VOICE WITH FULL SENTENCES].

## Consequences

### Positive
- Consequence 1

### Negative
- Trade-off 1

### Neutral
- Other effect 1
```
