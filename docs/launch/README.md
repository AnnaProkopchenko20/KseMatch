# Public pilot preparation

- [Readiness review and five live release gates](LAUNCH_READINESS_REVIEW.md)
- [Metrics handoff: short teammate update, formulas, dashboard and limitations](METRICS_HANDOFF.md)
- [Ukrainian announcement and follow-up drafts](LAUNCH_MESSAGES_UK.md)
- [Exact curated-event cleanup and remaining date limits](CURATED_EVENT_CLEANUP.md)
- [Full solo and multi-person manual scenarios](../MANUAL_EVENT_AND_FEEDBACK_TESTS.md)

The audit was prepared 4 December 2026 against baseline daaa858 plus the Unicode feedback transport fix. The accompanying release also opens feedback for events with a known start time and no end at midnight Kyiv time after the start date. Before deploying date-only event display, apply [the scheduled date migration](../../scripts/database/13-event-scheduled-date.sql) as the database owner. Review the target data before running the separate schedule backfill or copy cleanup. Populate actual pilot dates and exclusions before reporting metrics.
