-- Executar uma única vez em um schema Oracle de desenvolvimento vazio.
WHENEVER SQLERROR EXIT SQL.SQLCODE
SET DEFINE OFF

CREATE TABLE "Dealerships" (
    "Id" VARCHAR2(36 CHAR) NOT NULL PRIMARY KEY,
    "Name" VARCHAR2(150 CHAR) NOT NULL,
    "TimeZoneId" VARCHAR2(100 CHAR) NOT NULL,
    "OpensAtMinute" NUMBER(10) NOT NULL,
    "ClosesAtMinute" NUMBER(10) NOT NULL,
    "OpenDaysMask" NUMBER(10) NOT NULL,
    "MinLeadMinutes" NUMBER(10) NOT NULL,
    "MaxAdvanceDays" NUMBER(10) NOT NULL,
    "PreparationMinutes" NUMBER(10) NOT NULL,
    "MinCancelMinutes" NUMBER(10) NOT NULL,
    "MinDurationMinutes" NUMBER(10) NOT NULL,
    "MaxDurationMinutes" NUMBER(10) NOT NULL,
    CONSTRAINT "CK_Dealership_Hours" CHECK ("OpensAtMinute" >= 0 AND "ClosesAtMinute" <= 1440 AND "OpensAtMinute" < "ClosesAtMinute"),
    CONSTRAINT "CK_Dealership_Days" CHECK ("OpenDaysMask" BETWEEN 1 AND 127),
    CONSTRAINT "CK_Dealership_Rules" CHECK ("MinLeadMinutes" >= 0 AND "MaxAdvanceDays" BETWEEN 1 AND 365 AND "PreparationMinutes" BETWEEN 0 AND 1440 AND "MinCancelMinutes" >= 0 AND "MinDurationMinutes" > 0 AND "MaxDurationMinutes" BETWEEN "MinDurationMinutes" AND 1440)
);

CREATE TABLE "Vehicles" (
    "Id" VARCHAR2(36 CHAR) NOT NULL PRIMARY KEY,
    "DealershipId" VARCHAR2(36 CHAR) NOT NULL,
    "Brand" VARCHAR2(80 CHAR) NOT NULL,
    "Model" VARCHAR2(100 CHAR) NOT NULL,
    "Year" NUMBER(10) NOT NULL,
    "Code" VARCHAR2(30 CHAR) NOT NULL,
    "IsAvailable" NUMBER(1) NOT NULL,
    CONSTRAINT "FK_Vehicle_Dealer" FOREIGN KEY ("DealershipId") REFERENCES "Dealerships" ("Id"),
    CONSTRAINT "UQ_Vehicle_Ownership" UNIQUE ("Id", "DealershipId"),
    CONSTRAINT "UQ_Vehicle_Code" UNIQUE ("DealershipId", "Code"),
    CONSTRAINT "CK_Vehicle_Available" CHECK ("IsAvailable" IN (0, 1)),
    CONSTRAINT "CK_Vehicle_Year" CHECK ("Year" BETWEEN 1886 AND 2100)
);

CREATE TABLE "Customers" (
    "Id" VARCHAR2(36 CHAR) NOT NULL PRIMARY KEY,
    "Name" VARCHAR2(150 CHAR) NOT NULL,
    "Phone" VARCHAR2(20 CHAR),
    "Email" VARCHAR2(254 CHAR),
    CONSTRAINT "CK_Customer_Contact" CHECK ("Phone" IS NOT NULL OR "Email" IS NOT NULL)
);

CREATE TABLE "Appointments" (
    "Id" VARCHAR2(36 CHAR) NOT NULL PRIMARY KEY,
    "DealershipId" VARCHAR2(36 CHAR) NOT NULL,
    "VehicleId" VARCHAR2(36 CHAR) NOT NULL,
    "CustomerId" VARCHAR2(36 CHAR) NOT NULL,
    "StartUtc" TIMESTAMP(6) NOT NULL,
    "EndUtc" TIMESTAMP(6) NOT NULL,
    "DurationMinutes" NUMBER(10) NOT NULL,
    "Status" VARCHAR2(12 CHAR) NOT NULL,
    "CreatedAtUtc" TIMESTAMP(6) NOT NULL,
    "CancelledAtUtc" TIMESTAMP(6),
    "CancellationReason" VARCHAR2(500 CHAR),
    CONSTRAINT "FK_Appt_Dealer" FOREIGN KEY ("DealershipId") REFERENCES "Dealerships" ("Id"),
    CONSTRAINT "FK_Appt_Vehicle_Ownership" FOREIGN KEY ("VehicleId", "DealershipId") REFERENCES "Vehicles" ("Id", "DealershipId"),
    CONSTRAINT "FK_Appt_Customer" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id"),
    CONSTRAINT "CK_Appt_Duration" CHECK ("DurationMinutes" > 0 AND "EndUtc" > "StartUtc"),
    CONSTRAINT "CK_Appt_Status" CHECK (
        ("Status" = 'Scheduled' AND "CancelledAtUtc" IS NULL AND "CancellationReason" IS NULL)
        OR ("Status" = 'Cancelled' AND "CancelledAtUtc" IS NOT NULL AND "CancellationReason" IS NOT NULL)
    )
);
CREATE INDEX "IX_Appt_Vehicle_Status_Start" ON "Appointments" ("VehicleId", "Status", "StartUtc");
CREATE INDEX "IX_Appt_Dealer_Start" ON "Appointments" ("DealershipId", "StartUtc");
CREATE INDEX "IX_Appt_Customer" ON "Appointments" ("CustomerId");

-- Unidades independentes: horários e políticas ficam armazenados no banco.
INSERT INTO "Dealerships" VALUES ('11111111-1111-4111-8111-111111111111', 'Belém Centro', 'America/Belem', 540, 1080, 126, 60, 30, 15, 120, 30, 90);
INSERT INTO "Dealerships" VALUES ('22222222-2222-4222-8222-222222222222', 'Belém Norte', 'America/Belem', 480, 1020, 62, 120, 21, 20, 180, 30, 60);
INSERT INTO "Vehicles" VALUES ('33333333-3333-4333-8333-333333333333', '11111111-1111-4111-8111-111111111111', 'Toyota', 'Corolla', 2025, 'COR-001', 1);
INSERT INTO "Vehicles" VALUES ('44444444-4444-4444-8444-444444444444', '11111111-1111-4111-8111-111111111111', 'Honda', 'Civic', 2025, 'CIV-001', 1);
INSERT INTO "Vehicles" VALUES ('55555555-5555-4555-8555-555555555555', '22222222-2222-4222-8222-222222222222', 'Jeep', 'Compass', 2026, 'COM-002', 1);
COMMIT;
EXIT
