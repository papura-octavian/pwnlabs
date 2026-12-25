# Builds the installed form of pwnlabs: one program that holds the API and the pages. Nothing runs in this image; the
# result is copied out (docker build --output), so the computer needs neither .NET nor Node.js.
# pwnlabs runs outside Docker on purpose: it opens a lab only for the address its student works from, and Docker
# Desktop hides that address from a container.
FROM node:24-slim AS client
WORKDIR /client
COPY client/package.json client/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY client/ ./
RUN npx ng build --configuration production,lan

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server
ARG RUNTIME=linux-x64
WORKDIR /server
COPY server/src/ ./
RUN dotnet publish Pwnlabs.Api --configuration Release --runtime $RUNTIME --self-contained --output /app --nologo -v quiet

FROM scratch
COPY --from=server /app /
COPY --from=client /client/dist/pwnlabs-client/browser /wwwroot
COPY room-template /room-template
