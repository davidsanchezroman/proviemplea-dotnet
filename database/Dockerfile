FROM mcr.microsoft.com/mssql/server:2019-latest

WORKDIR /scripts
COPY . /scripts
RUN chmod +x /scripts/migrate.sh

ENTRYPOINT ["/bin/bash", "/scripts/migrate.sh"]
