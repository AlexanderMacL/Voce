-- Voce database schema, version 2 (PRAGMA user_version). Used for brand-new databases only;
-- older databases are upgraded by Data/Migrations.cs.

CREATE TABLE profiles (
    id                  INTEGER PRIMARY KEY AUTOINCREMENT,
    label               TEXT    NOT NULL,
    singer_name         TEXT    NOT NULL DEFAULT '',
    voice_part          TEXT    NOT NULL DEFAULT '',
    address             TEXT    NOT NULL DEFAULT '',
    email               TEXT    NOT NULL DEFAULT '',
    phone               TEXT    NOT NULL DEFAULT '',
    utr                 TEXT    NOT NULL DEFAULT '',
    bank_name           TEXT    NOT NULL DEFAULT '',
    account_name        TEXT    NOT NULL DEFAULT '',
    sort_code           TEXT    NOT NULL DEFAULT '',
    account_number      TEXT    NOT NULL DEFAULT '',
    payment_terms_days  INTEGER NULL     DEFAULT 30,      -- NULL: no payment terms / due date
    first_line_template TEXT    NOT NULL DEFAULT '{NAME}	{VOICE}	{FEE}',
    is_default          INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE employers (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    name         TEXT    NOT NULL,
    contact_name TEXT    NOT NULL DEFAULT '',
    address      TEXT    NOT NULL DEFAULT '',
    email        TEXT    NOT NULL DEFAULT '',
    notes        TEXT    NOT NULL DEFAULT '',
    is_archived  INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE events (
    id                INTEGER PRIMARY KEY AUTOINCREMENT,
    employer_id       INTEGER NOT NULL REFERENCES employers(id) ON DELETE CASCADE,
    name              TEXT    NOT NULL,
    default_fee_pence INTEGER NULL,
    is_archived       INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE invoices (
    id                  INTEGER PRIMARY KEY AUTOINCREMENT,
    number              TEXT    NOT NULL UNIQUE,
    issue_date          TEXT    NOT NULL,
    due_date            TEXT    NULL,
    employer_id         INTEGER NULL REFERENCES employers(id) ON DELETE SET NULL,
    profile_id          INTEGER NULL REFERENCES profiles(id) ON DELETE SET NULL,
    bill_to_name        TEXT    NOT NULL DEFAULT '',
    bill_to_address     TEXT    NOT NULL DEFAULT '',
    from_singer_name    TEXT    NOT NULL DEFAULT '',
    from_voice_part     TEXT    NOT NULL DEFAULT '',
    from_address        TEXT    NOT NULL DEFAULT '',
    from_email          TEXT    NOT NULL DEFAULT '',
    from_phone          TEXT    NOT NULL DEFAULT '',
    from_utr            TEXT    NOT NULL DEFAULT '',
    from_bank_name      TEXT    NOT NULL DEFAULT '',
    from_account_name   TEXT    NOT NULL DEFAULT '',
    from_sort_code      TEXT    NOT NULL DEFAULT '',
    from_account_number TEXT    NOT NULL DEFAULT '',
    notes               TEXT    NOT NULL DEFAULT '',
    paid_date           TEXT    NULL,
    pdf_path            TEXT    NULL,
    created_at          TEXT    NOT NULL,
    updated_at          TEXT    NOT NULL
);

CREATE INDEX ix_invoices_issue_date ON invoices(issue_date);

CREATE TABLE invoice_lines (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    invoice_id  INTEGER NOT NULL REFERENCES invoices(id) ON DELETE CASCADE,
    position    INTEGER NOT NULL,
    line_date   TEXT    NULL,
    description TEXT    NOT NULL DEFAULT '',
    fee_pence   INTEGER NULL
);

-- One row per numbering scope (the number pattern rendered with its counter replaced by '#',
-- e.g. '2026-11-17-#' for a per-day counter). Guarantees deleted numbers are never reused.
CREATE TABLE number_sequences (
    scope      TEXT    PRIMARY KEY,
    last_value INTEGER NOT NULL
);

CREATE TABLE settings (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

PRAGMA user_version = 2;
