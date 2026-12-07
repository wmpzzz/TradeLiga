BEGIN;
ALTER TABLE "AppUsers"
    ADD COLUMN IF NOT EXISTS "SellerRequestId" uuid,
    ADD COLUMN IF NOT EXISTS "SellerRequestFeedback" varchar(400),
    ADD COLUMN IF NOT EXISTS "SessionStamp" uuid;

ALTER TABLE "SupportTickets"
    ADD COLUMN IF NOT EXISTS "OrderId" integer REFERENCES "Orders" ("Id") ON DELETE SET NULL;
CREATE INDEX IF NOT EXISTS "IX_SupportTickets_OrderId" ON "SupportTickets" ("OrderId");
COMMIT;
