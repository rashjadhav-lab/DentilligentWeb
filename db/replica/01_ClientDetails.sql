-- Exact replica of the production ClientDetails table, for LOCAL DEV / TESTS ONLY.
-- Never run against production. Column names, types and defaults must match production byte for byte.
CREATE TABLE IF NOT EXISTS ClientDetails (
    ClientID INT NOT NULL AUTO_INCREMENT,
    Name TEXT,
    Phone BIGINT DEFAULT NULL,
    Address LONGTEXT,
    EmailAddress TEXT NOT NULL,
    Password TEXT NOT NULL,
    IsAdmin TINYINT(1) NOT NULL DEFAULT '0',
    IsActive TINYINT(1) NOT NULL DEFAULT '0',
    StateCode VARCHAR(100) DEFAULT NULL,
    City VARCHAR(500) DEFAULT NULL,
    ScannerID INT DEFAULT '0',
    OtherPhone VARCHAR(45) DEFAULT NULL,
    LoginTypesID INT DEFAULT '1',
    DeliveryBoyID INT DEFAULT NULL,
    Area VARCHAR(100) DEFAULT NULL,
    IsContinue TINYINT(1) DEFAULT '1',
    SplInstruction MEDIUMTEXT NOT NULL,
    Lat DECIMAL(10,6) DEFAULT NULL,
    Lng DECIMAL(10,6) DEFAULT NULL,
    GPSAddress MEDIUMTEXT,
    PRIMARY KEY (ClientID)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
