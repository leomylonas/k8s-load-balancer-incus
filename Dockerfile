# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
WORKDIR /src

# Copy project files first to maximize restore layer cache hits.
COPY K8sLoadBalancerIncus.Controller/K8sLoadBalancerIncus.Controller.csproj K8sLoadBalancerIncus.Controller/

RUN dotnet restore K8sLoadBalancerIncus.Controller/K8sLoadBalancerIncus.Controller.csproj

FROM restore AS publish
WORKDIR /src

# Copy the remaining source only after restore has been cached.
COPY . .

RUN dotnet publish K8sLoadBalancerIncus.Controller/K8sLoadBalancerIncus.Controller.csproj \
	-c Release \
	-o /app/publish \
	--no-restore \
	/p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app

# Run as non-root for better container hardening.
RUN useradd --create-home --uid 10001 appuser

COPY --from=publish /app/publish ./

USER 10001
ENTRYPOINT ["dotnet", "K8sLoadBalancerIncus.Controller.dll"]
