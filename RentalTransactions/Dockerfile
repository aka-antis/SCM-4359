FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY assignment-config.json ./
COPY capacity.proto ./
COPY RentalTransactions/ RentalTransactions/
RUN dotnet publish RentalTransactions/RentalTransactions.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "RentalTransactions.dll"]