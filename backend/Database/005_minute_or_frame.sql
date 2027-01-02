/* How a table is charged is decided in the setup only: by the minute or by the frame, never both. */

UPDATE TableRates SET ChargeBy = 1, RatePerFrame = 0 WHERE ChargeBy = 3;
ALTER TABLE TableRates DROP CONSTRAINT CK_TableRates_ChargeBy;
ALTER TABLE TableRates ADD CONSTRAINT CK_TableRates_ChargeBy CHECK (ChargeBy IN (1,2)); -- 1=Per minute, 2=Per frame
ALTER TABLE SessionRequests DROP COLUMN ChargeBy;
