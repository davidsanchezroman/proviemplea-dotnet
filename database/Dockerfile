FROM mcr.microsoft.com/mssql/server:2019-latest

WORKDIR /scripts
COPY . /scripts

ENTRYPOINT ["/bin/bash", "/scripts/migrate.sh"]
