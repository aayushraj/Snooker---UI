/* Charging by frame, and a new price when a game moves to a table with another rate. */

ALTER TABLE TableRates ADD
    ChargeBy TINYINT NOT NULL CONSTRAINT DF_TableRates_ChargeBy DEFAULT 1
        CONSTRAINT CK_TableRates_ChargeBy CHECK (ChargeBy IN (1,2,3)), -- 1=Per minute, 2=Per frame, 3=The customer chooses
    RatePerFrame DECIMAL(12,2) NOT NULL CONSTRAINT DF_TableRates_RatePerFrame DEFAULT 0
        CONSTRAINT CK_TableRates_RatePerFrame CHECK (RatePerFrame >= 0);

-- The price columns of a session describe the table it is at now. What was played before a change of rate is in SessionParts.
ALTER TABLE TableSessions ADD
    TableRateId INT NULL REFERENCES TableRates(TableRateId),
    ChargeBy TINYINT NOT NULL CONSTRAINT DF_TableSessions_ChargeBy DEFAULT 1
        CONSTRAINT CK_TableSessions_ChargeBy CHECK (ChargeBy IN (1,2)), -- 1=Per minute, 2=Per frame
    RatePerFrame DECIMAL(12,2) NOT NULL CONSTRAINT DF_TableSessions_RatePerFrame DEFAULT 0,
    Frames INT NOT NULL CONSTRAINT DF_TableSessions_Frames DEFAULT 0; -- finished frames at the present rate
GO
UPDATE s SET TableRateId = t.TableRateId FROM TableSessions s JOIN SnookerTables t ON t.TableId = s.TableId;

CREATE TABLE SessionParts (
    SessionPartId INT IDENTITY(1,1) PRIMARY KEY,
    SessionId INT NOT NULL REFERENCES TableSessions(SessionId),
    TableId INT NOT NULL REFERENCES SnookerTables(TableId),
    ChargeBy TINYINT NOT NULL CHECK (ChargeBy IN (1,2)),
    RatePerMinute DECIMAL(12,4) NOT NULL,
    RatePerFrame DECIMAL(12,2) NOT NULL,
    Frames INT NOT NULL,
    PlayedMinutes INT NOT NULL,
    Amount DECIMAL(12,2) NOT NULL,
    EndTime DATETIME2(0) NOT NULL, -- when the game moved
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1
);
CREATE INDEX IX_SessionParts_Session ON SessionParts(SessionId);

ALTER TABLE SessionRequests ADD ChargeBy TINYINT NULL; -- what the customer chose
