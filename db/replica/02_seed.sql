-- Synthetic test data only. No real clients. Covers every login edge case.
INSERT INTO ClientDetails
 (ClientID, Name, Phone, Address, EmailAddress, Password, IsAdmin, IsActive, City, ScannerID, SplInstruction)
VALUES
 (1001, 'Active Client',        9800000001, '1 Test Road', 'active@test.local',          'x', 0, 1, 'Pune',   11, ''),
 (1002, 'Inactive Client',      9800000002, '2 Test Road', 'inactive@test.local',        'x', 0, 0, 'Pune',   12, ''),
 (1003, 'Portal Admin',         9800000003, '3 Test Road', 'admin@test.local',           'x', 1, 1, 'Mumbai', 0,  ''),
 (1004, 'Dup Clinic A',         9800000044, '4 Test Road', 'dup@test.local',             'x', 0, 1, 'Nashik', 14, ''),
 (1005, 'Dup Clinic B',         919800000044, '5 Test Road', ' DUP@Test.local ',           'x', 0, 1, 'Nashik', 15, ''),
 (1006, 'Dup Inactive',         9800000006, '6 Test Road', 'mixed@test.local',           'x', 0, 0, 'Satara', 16, ''),
 (1007, 'Mixed Active',         9800000007, '7 Test Road', 'Mixed@test.local',           'x', 0, 1, 'Satara', 17, ''),
 (1008, 'Inactive Admin',       9800000008, '8 Test Road', 'oldadmin@test.local',        'x', 1, 0, 'Pune',   0,  '');
-- Phone edge cases: 1004/1005 share a mobile (one stored with 91 prefix). 1009 has no phone.
INSERT INTO ClientDetails (ClientID, Name, Phone, EmailAddress, Password, IsAdmin, IsActive, City, SplInstruction)
VALUES (1009, 'No Phone Client', NULL, '', 'x', 0, 1, 'Pune', '');
