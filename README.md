# CarolCare Backend

API REST para autenticación, sesiones y gestión de inventario de CarolCare. Está construida con ASP.NET Core 10, Entity Framework Core y SQL Server.

## Requisitos

- .NET SDK 10
- SQL Server; para desarrollo local se configura `localhost\SQLEXPRESS`

## Estructura

```text
CarolCare.sln
CarolCare.Api/
  Contracts/       DTO y envoltura estándar de respuestas
  Controllers/     Endpoints REST
  Data/            DbContext y migraciones EF Core
  Models/          Entidades persistidas
  Security/        Autenticación, sesiones y autorización
CarolCare.Api.Tests/
```

## Configuración local

En Development, la API usa `CarolCareAuthDev` y aplica las migraciones al iniciar. La cadena de conexión se puede reemplazar con `ConnectionStrings__CarolCare`. El puerto HTTP local es `4000`.

En el primer inicio se puede crear un administrador mediante variables de entorno. La provisión solo ocurre si todavía no existe una cuenta `ADMIN`; el registro público permanece limitado al rol `OPERATOR`.

```powershell
$env:Auth__BootstrapAdmin__Name = "Ana Morales"
$env:Auth__BootstrapAdmin__Email = "ana@carolcare.local"
$env:Auth__BootstrapAdmin__Password = Read-Host "Contraseña inicial"
dotnet run --project CarolCare.Api/CarolCare.Api.csproj
Remove-Item Env:Auth__BootstrapAdmin__Name, Env:Auth__BootstrapAdmin__Email, Env:Auth__BootstrapAdmin__Password
```

Fuera de Development, configura `Auth__SigningKey` con un valor seguro y establece `ConnectionStrings__CarolCare`. No guardes esos valores en el repositorio.

## Endpoints disponibles

| Método | Ruta | Acceso |
| --- | --- | --- |
| `POST` | `/api/auth/register` | Público; crea `OPERATOR` |
| `POST` | `/api/auth/login` | Público |
| `POST` | `/api/auth/refresh` | Público; requiere refresh token |
| `POST` | `/api/auth/logout` | Sesión autenticada |
| `GET` | `/api/auth/sessions` | Sesión autenticada |
| `GET` | `/api/inventory` | Sesión autenticada |
| `POST` | `/api/inventory` | `ADMIN`, `WAREHOUSE_MANAGER` |
| `PATCH` | `/api/inventory/{id}` | `ADMIN`, `WAREHOUSE_MANAGER` |
| `DELETE` | `/api/inventory/{id}` | `ADMIN`, `WAREHOUSE_MANAGER` |
| `GET` | `/health` | Público |

Las respuestas de API usan la envoltura `ApiResponse<T>`. La autenticación utiliza JWT y tokens de renovación persistidos como hashes.

## Build y pruebas

```powershell
dotnet restore CarolCare.sln
dotnet build CarolCare.sln
dotnet test CarolCare.sln
dotnet run --project CarolCare.Api/CarolCare.Api.csproj
```

## Docker

El `Dockerfile` de `CarolCare.Api` genera una imagen con ASP.NET Core 10. El `compose.yaml` del repositorio frontend inicia esta API junto con SQL Server y el sitio web. Consulta allí el procedimiento de clonación y arranque completo. La configuración Compose usa SQL Server Developer y el entorno `Development`; está pensada para desarrollo y presentaciones, no para producción.
