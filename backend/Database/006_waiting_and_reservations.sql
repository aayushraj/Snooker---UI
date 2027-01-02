/* One waiting list for the whole club, and reservations taken by the staff. */

CREATE TABLE WaitingList (
    WaitingId INT IDENTITY(1,1) PRIMARY KEY,
    SortOrder INT NOT NULL DEFAULT 0, -- the lowest is next
    TableId INT NULL REFERENCES SnookerTables(TableId), -- only this table, NULL = any
    GuestDeviceId INT NULL REFERENCES GuestDevices(GuestDeviceId), -- NULL = written down by the staff
    GuestName NVARCHAR(100) NOT NULL,
    InvitedTableId INT NULL REFERENCES SnookerTables(TableId), -- kept free for them until ExpiresAt
    ExpiresAt DATETIME2(0) NULL,
    RequestId INT NULL REFERENCES SessionRequests(RequestId), -- they accepted and now wait for the staff
    SessionId INT NULL REFERENCES TableSessions(SessionId),
    CreatedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy INT NOT NULL REFERENCES Users(UserId),
    ModifiedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    ModifiedBy INT NOT NULL REFERENCES Users(UserId),
    Status TINYINT NOT NULL DEFAULT 1, -- 1=Waiting, 2=Invited, 3=Played, 4=Left, 5=Removed by the staff, 6=Did not come in time
    CHECK (Status <> 2 OR (InvitedTableId IS NOT NULL AND ExpiresAt IS NOT NULL))
);
CREATE UNIQUE INDEX UX_WaitingList_OncePerPhone ON WaitingList(GuestDeviceId) WHERE GuestDeviceId IS NOT NULL AND Status IN (1,2);
CREATE UNIQUE INDEX UX_WaitingList_OneInvitedPerTable ON WaitingList(InvitedTableId) WHERE Status = 2;

ALTER TABLE TableReservations ADD GuestName NVARCHAR(100) NULL, Notes NVARCHAR(200) NULL;
ALTER TABLE TableReservations ALTER COLUMN CancelReason NVARCHAR(300) NULL;
ALTER TABLE SessionRequests ADD ReservationId INT NULL REFERENCES TableReservations(ReservationId); -- the customer says it is theirs

INSERT INTO SystemSettings (SettingKey, SettingValue, DataType, Category, Description, CreatedBy, ModifiedBy) VALUES
('QUEUE_CLAIM_MINUTES', '5', 'Integer', 'Booking', 'How long a table is kept for an invited customer', 1, 1),
('RESERVATION_HOLD_MINUTES', '30', 'Integer', 'Booking', 'A reserved table is kept free this long before the start', 1, 1);

INSERT INTO Permissions (PermissionCode, Module, Description, CreatedBy, ModifiedBy) VALUES
('QUEUE.MANAGE', 'Bookings', 'Manage the waiting list', 1, 1),
('RESERVATION.MANAGE', 'Bookings', 'Take, change and cancel reservations, and see phone numbers', 1, 1);

INSERT INTO RolePermissions (RoleId, PermissionId, CreatedBy, ModifiedBy)
SELECT r.RoleId, p.PermissionId, 1, 1 FROM Roles r CROSS JOIN Permissions p
WHERE r.RoleName IN ('Owner', 'Staff') AND p.Module = 'Bookings';
GO
