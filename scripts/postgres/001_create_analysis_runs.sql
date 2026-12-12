BEGIN;

CREATE TABLE IF NOT EXISTS schemaguard_analysis_runs (
    id text PRIMARY KEY,
    organization_id text NOT NULL,
    result_json jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

ALTER TABLE schemaguard_analysis_runs
    ADD COLUMN IF NOT EXISTS organization_id text NOT NULL DEFAULT 'legacy';

CREATE INDEX IF NOT EXISTS ix_schemaguard_analysis_runs_org_created
    ON schemaguard_analysis_runs (organization_id, created_at DESC);

COMMIT;
