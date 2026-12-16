FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY assignment-config.json ./
COPY capacity.proto ./
COPY RentalCredits/ RentalCredits/
RUN dotnet publish RentalCredits/RentalCredits.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV Kestrel__Endpoints__Grpc__Url=http://0.0.0.0:5001
EXPOSE 5001
ENTRYPOINT ["dotnet", "RentalCredits.dll"]