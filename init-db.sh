
#!/bin/bash
set -e

# Find sqlcmd
if [ -x /opt/mssql-tools18/bin/sqlcmd ]; then
    SQLCMD=/opt/mssql-tools18/bin/sqlcmd
elif [ -x /opt/mssql-tools/bin/sqlcmd ]; then
    SQLCMD=/opt/mssql-tools/bin/sqlcmd
else
    echo "ERROR: sqlcmd was not found."
    exit 1
fi

echo "Waiting for SQL Server..."

until "$SQLCMD" \
    -S db,1433 \
    -U sa \
    -P "$DB_SA_PASSWORD" \
    -C \
    -Q "SELECT 1" >/dev/null 2>&1
do
    sleep 2
done

echo "SQL Server is ready."

# Step 1: Create database
echo "Creating database..."

"$SQLCMD" \
    -S db,1433 \
    -U sa \
    -P "$DB_SA_PASSWORD" \
    -C -b -d master \
    -Q "
IF DB_ID(N'${DB_NAME}') IS NULL
    CREATE DATABASE [${DB_NAME}];
"

# Step 2: Create application login
echo "Creating application login..."

"$SQLCMD" \
    -S db,1433 \
    -U sa \
    -P "$DB_SA_PASSWORD" \
    -C -b -d master \
    -v AppPassword="$DB_PASSWORD" \
    -Q "
IF NOT EXISTS (
    SELECT 1 FROM sys.sql_logins WHERE name = N'${DB_USER}'
)
BEGIN
    CREATE LOGIN [${DB_USER}]
    WITH PASSWORD = '\$(AppPassword)', CHECK_POLICY = ON;
END;
"

# Step 3: Create database user
echo "Creating database user..."

"$SQLCMD" \
    -S db,1433 \
    -U sa \
    -P "$DB_SA_PASSWORD" \
    -C -b -d "$DB_NAME" \
    -Q "
IF NOT EXISTS (
    SELECT 1 FROM sys.database_principals WHERE name = N'${DB_USER}'
)
BEGIN
    CREATE USER [${DB_USER}] FOR LOGIN [${DB_USER}];
END;

ALTER ROLE db_owner ADD MEMBER [${DB_USER}];
"

echo "Database and application user setup completed."
