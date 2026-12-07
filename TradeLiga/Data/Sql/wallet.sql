BEGIN;
CREATE TABLE IF NOT EXISTS "WalletRequests" (
    "Id" uuid PRIMARY KEY,
    "UserId" text NOT NULL REFERENCES "AppUsers" ("Id") ON DELETE CASCADE,
    "Kind" integer NOT NULL,
    "Amount" numeric(12,2) NOT NULL CONSTRAINT "CK_WalletRequests_Amount" CHECK ("Amount" > 0),
    "Status" integer NOT NULL,
    "CreatedAtUtc" timestamp with time zone NOT NULL,
    "ReviewedAtUtc" timestamp with time zone,
    "ReviewedById" text
);
CREATE INDEX IF NOT EXISTS "IX_WalletRequests_UserId_CreatedAtUtc" ON "WalletRequests" ("UserId", "CreatedAtUtc");
CREATE INDEX IF NOT EXISTS "IX_WalletRequests_Status_CreatedAtUtc" ON "WalletRequests" ("Status", "CreatedAtUtc");
COMMIT;
