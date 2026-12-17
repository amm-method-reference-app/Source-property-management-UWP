namespace PropertyInsurance.Core.Data
{
    /// <summary>
    /// SQLite schema for the demo database. Money is stored as TEXT with two decimals and converted with
    /// decimal arithmetic in C#, because SQLite has no decimal type. Dates are yyyy-MM-dd text; timestamps are ISO-8601 UTC.
    /// Each statement is executed separately (the provider runs one statement per command).
    /// </summary>
    public static class Schema
    {
        public static readonly string[] Statements =
        {
            @"CREATE TABLE IF NOT EXISTS app_meta (
                key   TEXT PRIMARY KEY,
                value TEXT NOT NULL)",

            @"CREATE TABLE IF NOT EXISTS app_user (
                id                 INTEGER PRIMARY KEY AUTOINCREMENT,
                user_name          TEXT NOT NULL UNIQUE COLLATE NOCASE,
                full_name          TEXT NOT NULL,
                role               TEXT NOT NULL CHECK (role IN ('ADMIN','UNDERWRITER','AGENT','CLAIMS','BILLING')),
                password_hash      TEXT NOT NULL,
                is_active          INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0,1)),
                failed_attempts    INTEGER NOT NULL DEFAULT 0 CHECK (failed_attempts >= 0),
                locked_until_utc   TEXT NULL,
                password_set_utc   TEXT NOT NULL)",

            @"CREATE TABLE IF NOT EXISTS customer (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                first_name    TEXT NOT NULL,
                last_name     TEXT NOT NULL,
                date_of_birth TEXT NOT NULL,
                postal_code   TEXT NOT NULL,
                email         TEXT NULL,
                created_utc   TEXT NOT NULL)",

            @"CREATE INDEX IF NOT EXISTS ix_customer_name ON customer (last_name, first_name)",
            @"CREATE INDEX IF NOT EXISTS ix_customer_dup ON customer (last_name, date_of_birth, postal_code)",

            @"CREATE TABLE IF NOT EXISTS property (
                id               INTEGER PRIMARY KEY AUTOINCREMENT,
                customer_id      INTEGER NOT NULL REFERENCES customer (id),
                address          TEXT NOT NULL,
                postal_code      TEXT NOT NULL,
                construction     TEXT NOT NULL CHECK (construction IN ('FRAME','MASONRY','FIRE_RESISTIVE')),
                protection_class INTEGER NOT NULL CHECK (protection_class BETWEEN 1 AND 10),
                roof_age_years   INTEGER NOT NULL CHECK (roof_age_years BETWEEN 0 AND 100))",

            @"CREATE INDEX IF NOT EXISTS ix_property_customer ON property (customer_id)",

            @"CREATE TABLE IF NOT EXISTS policy (
                id                 INTEGER PRIMARY KEY AUTOINCREMENT,
                policy_number      TEXT NOT NULL UNIQUE,
                customer_id        INTEGER NOT NULL REFERENCES customer (id),
                property_id        INTEGER NOT NULL REFERENCES property (id),
                coverage_limit     TEXT NOT NULL,
                premium            TEXT NOT NULL,
                effective_date     TEXT NOT NULL,
                expiry_date        TEXT NOT NULL,
                status             TEXT NOT NULL CHECK (status IN ('QUOTED','REFERRED','ACTIVE','CANCELLED','EXPIRED','DECLINED')),
                referral_required  INTEGER NOT NULL CHECK (referral_required IN (0,1)),
                referral_reason    TEXT NULL,
                CHECK (expiry_date > effective_date))",

            @"CREATE INDEX IF NOT EXISTS ix_policy_customer ON policy (customer_id)",
            @"CREATE INDEX IF NOT EXISTS ix_policy_status_expiry ON policy (status, expiry_date)",

            @"CREATE TABLE IF NOT EXISTS claim (
                id             INTEGER PRIMARY KEY AUTOINCREMENT,
                claim_number   TEXT NOT NULL UNIQUE,
                policy_id      INTEGER NOT NULL REFERENCES policy (id),
                loss_date      TEXT NOT NULL,
                reported_utc   TEXT NOT NULL,
                cause          TEXT NOT NULL CHECK (cause IN ('FIRE','WATER','THEFT','WIND','OTHER')),
                status         TEXT NOT NULL CHECK (status IN ('OPEN','CLOSED')),
                reserve_amount TEXT NOT NULL DEFAULT '0.00',
                paid_amount    TEXT NOT NULL DEFAULT '0.00',
                fraud_score    INTEGER NOT NULL DEFAULT 0 CHECK (fraud_score >= 0),
                siu_referral   INTEGER NOT NULL DEFAULT 0 CHECK (siu_referral IN (0,1)))",

            @"CREATE INDEX IF NOT EXISTS ix_claim_policy ON claim (policy_id)",

            @"CREATE TABLE IF NOT EXISTS payment (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                policy_id    INTEGER NOT NULL REFERENCES policy (id),
                claim_id     INTEGER NULL REFERENCES claim (id),
                kind         TEXT NOT NULL CHECK (kind IN ('PREMIUM','CLAIM')),
                amount       TEXT NOT NULL,
                created_utc  TEXT NOT NULL,
                created_by   TEXT NOT NULL,
                CHECK ((kind = 'CLAIM' AND claim_id IS NOT NULL) OR (kind = 'PREMIUM' AND claim_id IS NULL)))",

            @"CREATE INDEX IF NOT EXISTS ix_payment_policy ON payment (policy_id)",

            @"CREATE TABLE IF NOT EXISTS audit_log (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                occurred_utc TEXT NOT NULL,
                user_name    TEXT NOT NULL,
                action       TEXT NOT NULL,
                entity       TEXT NOT NULL,
                entity_id    TEXT NOT NULL,
                outcome      TEXT NOT NULL CHECK (outcome IN ('SUCCESS','DENIED','FAILED')),
                detail       TEXT NULL)",

            @"CREATE INDEX IF NOT EXISTS ix_audit_time ON audit_log (occurred_utc)",

            @"CREATE TABLE IF NOT EXISTS batch_job_log (
                id                INTEGER PRIMARY KEY AUTOINCREMENT,
                job_name          TEXT NOT NULL,
                started_utc       TEXT NOT NULL,
                finished_utc      TEXT NOT NULL,
                records_affected  INTEGER NOT NULL,
                outcome           TEXT NOT NULL CHECK (outcome IN ('SUCCESS','FAILED')),
                message           TEXT NULL)"
        };
    }
}
