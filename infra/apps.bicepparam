using './apps.bicep'
param version = readEnvironmentVariable('VERSION')
param appDbUser = readEnvironmentVariable('APP_DB_USER')
param appDbPassword = readEnvironmentVariable('APP_DB_PASSWORD')
param jwtKey = readEnvironmentVariable('JWT_KEY')
param adminEmail = readEnvironmentVariable('ADMIN_EMAIL', '')
param adminPassword = readEnvironmentVariable('ADMIN_PASSWORD', '')
param adminRun = readEnvironmentVariable('ADMIN_RUN', '')
