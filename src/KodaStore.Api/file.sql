SELECT name FROM sys.databases;

SELECT DB_NAME () AS CurrentDatabase;

USE ecommercedb;

select * from Product
SELECT
    TABLE_SCHEMA,
    TABLE_NAME,
    COLUMN_NAME
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'RefreshTokens';