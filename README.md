# dotnet-task-manager-api

API REST para gestionar tareas personales con autenticación JWT, pensada como backend de una aplicación frontend y como muestra de código ASP.NET Core para una primera oportunidad como desarrollador .NET junior.

[![CI](https://github.com/Lucas-Santamria390/dotnet-task-manager-api/actions/workflows/ci.yml/badge.svg)](https://github.com/Lucas-Santamria390/dotnet-task-manager-api/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![License](https://img.shields.io/badge/license-MIT-green)

## Demo y documentación

No hay demo pública alojada: el proyecto se ejecuta en local o con Docker. La documentación interactiva se genera con OpenAPI nativo y se sirve con Scalar:

- OpenAPI: `http://localhost:8080/openapi/v1.json` (Docker) o `http://localhost:5080/openapi/v1.json` en local.
- UI Scalar: `http://localhost:8080/scalar/v1` tras `docker compose up`, o `http://localhost:5080/scalar/v1` en local.
- La raíz (`/`) redirige a la UI de Scalar.

Pasos para publicarla en un hosting gratuito (pendiente):

<!-- TODO: elegir hosting (Azure App Service, Fly.io o Render), configurar Jwt__Key como secreto y añadir el enlace aquí. -->

## El problema

Una aplicación frontend necesita un backend donde cada usuario registre sus propias tareas, las consulte con filtros y no pueda ver las de los demás. Muchos ejemplos de CRUD no cubren autenticación, autorización por propietario ni un contrato de errores consistente.

Esta API resuelve esos tres puntos: registro y login con JWT, aislamiento de datos por usuario y respuestas de error en formato ProblemDetails que el cliente puede interpretar sin adivinar.

## Stack

| Capa | Tecnología |
|---|---|
| Runtime | .NET 10, C# 14 |
| API | ASP.NET Core minimal APIs, OpenAPI nativo, Scalar UI |
| Persistencia | EF Core 10, SQLite, migraciones versionadas |
| Seguridad | JWT Bearer (HS256), PBKDF2-SHA256 para contraseñas, rate limiting en auth |
| Tests | xUnit, `WebApplicationFactory`, SQLite in-memory |
| Infraestructura | Docker multi-stage, `docker compose`, GitHub Actions |
| Errores | ProblemDetails (`application/problem+json`) |

## Arquitectura

```mermaid
flowchart LR
    C[Cliente HTTP] --> E[Endpoints<br/>minimal APIs]
    E --> S[Servicios<br/>lógica de negocio]
    S --> D[EF Core<br/>DbContext + migraciones]
    D --> DB[(SQLite)]
    E -.-> J[JWT Bearer<br/>autenticación y ownership]
    J -.-> S
```

Decisiones técnicas y su porqué:

- **Minimal APIs** en lugar de MVC: menos ceremonia, arranque más rápido y endpoints agrupados por recurso, adecuado para una API pequeña con contrato claro.
- **SQLite** para la demo: no requiere infraestructura y el archivo se versiona con migraciones. Cambiar a PostgreSQL implica sustituir el proveedor de EF Core y ajustar la cadena de conexión; el resto del código no depende del motor.
- **JWT stateless**: el servidor no guarda sesión; cada petición lleva el token y el endpoint obtiene el identificador del usuario de los claims para filtrar por propietario.
- **PBKDF2-SHA256**: derivación de contraseña con sal por usuario, sin dependencias externas ni secretos adicionales.
- **ProblemDetails** como único contrato de error: validación, 401, 404 y 429 comparten forma (`type`, `title`, `status`, `detail`, `errors`), lo que simplifica el manejo en el frontend.
- **Migraciones EF Core versionadas**: el esquema evoluciona con archivos revisables y se aplica automáticamente al arrancar la API (salvo en el entorno `Testing`, donde los tests crean la base en memoria).
- **Tests de integración reales** con `WebApplicationFactory` y SQLite in-memory: ejercitan pipeline HTTP, autenticación, autorización y persistencia sin mocks de base de datos.

## Cómo ejecutarlo en local

Requisitos: .NET SDK 10. El repositorio incluye un manifiesto de herramientas locales; si quieres usar `dotnet ef`, ejecuta antes `dotnet tool restore`.

Windows PowerShell:

```powershell
dotnet restore
$env:Jwt__Key="clave-de-desarrollo-de-mas-de-32-bytes-0001"
dotnet run --project src/TaskManager.Api
```

Linux / macOS:

```bash
dotnet restore
export Jwt__Key="clave-de-desarrollo-de-mas-de-32-bytes-0001"
dotnet run --project src/TaskManager.Api
```

La API aplica las migraciones de EF Core al arrancar (el archivo `app.db` se crea junto al proyecto). La URL base es `http://localhost:5080` y la documentación queda en `http://localhost:5080/scalar/v1`. Si prefieres aplicarlas a mano: `dotnet ef database update --project src/TaskManager.Api`.

En entorno `Development` existe una clave JWT de desarrollo para facilitar la primera ejecución. En producción `Jwt__Key` es obligatoria, debe tener más de 32 bytes y no debe estar en el repositorio: se inyecta como variable de entorno o secreto del proveedor.

## Docker

```bash
docker build -t dotnet-task-manager-api .
docker run --rm -p 8080:8080 -v "$PWD/data:/data" -e Jwt__Key="clave-de-desarrollo-de-mas-de-32-bytes-0001" dotnet-task-manager-api
docker compose up --build
```

Con `docker compose`, el archivo SQLite se guarda en el volumen nombrado `taskmanager-data`, de modo que los datos sobreviven a reinicios del contenedor (`docker compose down -v` los borra). La API queda disponible en `http://localhost:8080` y Scalar en `http://localhost:8080/scalar/v1`.

## Ejemplos con curl

Los ejemplos usan variables de shell y funcionan sin `jq` (la versión con `jq` solo extrae el token automáticamente). Están escritos para bash; en PowerShell, adapta las comillas o usa el archivo `TaskManager.Api.http` incluido en el proyecto.

```bash
BASE_URL=http://localhost:5080
EMAIL="lucas@example.com"
PASSWORD="ContraseñaSegura123!"
```

### Registro

```bash
curl -i -X POST "$BASE_URL/api/auth/register" \
  -H "Content-Type: application/json" \
  -d "{\"email\":\"$EMAIL\",\"password\":\"$PASSWORD\",\"displayName\":\"Lucas\"}"
```

### Login y captura del token

```bash
TOKEN=$(curl -s -X POST "$BASE_URL/api/auth/login" \
  -H "Content-Type: application/json" \
  -d "{\"email\":\"$EMAIL\",\"password\":\"$PASSWORD\"}" \
  | jq -r '.token')
```

Sin `jq`, ejecuta la misma petición con `-i`, copia el valor del campo `token` de la respuesta y asigna `TOKEN="..."` manualmente.

### Crear una tarea

```bash
curl -i -X POST "$BASE_URL/api/tasks" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"title":"Preparar entrevista técnica","description":"Repasar EF Core y minimal APIs","priority":"High"}'
```

### Listar con filtros y paginación

```bash
curl -s "$BASE_URL/api/tasks?status=Pending&priority=High&search=entrevista&page=1&pageSize=10" \
  -H "Authorization: Bearer $TOKEN"
```

`status` admite `Pending`, `InProgress` y `Completed`; `priority` admite `Low`, `Medium` y `High`; `pageSize` va de 1 a 50.

### Consultar, actualizar y completar

```bash
# Usa el id devuelto por la petición de creación.
TASK_ID="a1b2c3d4-0000-0000-0000-000000000000"

curl -s "$BASE_URL/api/tasks/$TASK_ID" -H "Authorization: Bearer $TOKEN"

curl -i -X PUT "$BASE_URL/api/tasks/$TASK_ID" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"title":"Preparar entrevista técnica","description":"Repasar EF Core, minimal APIs y tests","status":"InProgress","priority":"High"}'

curl -i -X PATCH "$BASE_URL/api/tasks/$TASK_ID/complete" \
  -H "Authorization: Bearer $TOKEN"
```

### Borrar una tarea

```bash
curl -i -X DELETE "$BASE_URL/api/tasks/$TASK_ID" -H "Authorization: Bearer $TOKEN"
```

### Ejemplo de error 400 (ProblemDetails)

```bash
curl -i -X POST "$BASE_URL/api/tasks" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"title":"","priority":"High"}'
```

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Title": ["The Title field is required."]
  },
  "traceId": "00-a954858c7568dcdf8d6b30a6485f604e-05f87d3f79563de1-00"
}
```

Los mensajes de validación provienen de las anotaciones de datos de los DTO (en inglés, siguiendo la convención del código). Un JSON malformado también devuelve `400` con ProblemDetails en lugar de un error 500.

Otros códigos esperables: `401` sin token o con token inválido, `404` al pedir una tarea de otro usuario o inexistente, `429` al superar el límite de peticiones en los endpoints de autenticación.

### Health check

```bash
curl -i "$BASE_URL/health"
```

## Tests

```bash
dotnet test
```

Cobertura con colector integrado:

```bash
dotnet test --collect:"XPlat Code Coverage"
```

En CI se ejecutan además `dotnet build -warnaserror` y `dotnet format --verify-no-changes`, de modo que el repositorio llega formateado y sin warnings.

Qué cubren los 23 tests de integración y de servicio:

- Registro y login: alta correcta, email duplicado, credenciales inválidas.
- Ownership: un usuario no puede leer, modificar ni borrar tareas de otro.
- Validación de entrada y formato ProblemDetails en los errores.
- CRUD completo y endpoint de completar.
- Filtros por `status` y `priority`, búsqueda por texto y paginación.
- Health check con comprobación de base de datos.

## Estructura del repositorio

```
dotnet-task-manager-api/
├── src/
│   └── TaskManager.Api/
│       ├── Domain/        # Entidades y enums (tarea, estado, prioridad)
│       ├── Data/          # DbContext, configuración y migraciones
│       ├── Contracts/     # DTOs de entrada y salida
│       ├── Endpoints/     # Minimal APIs agrupadas por recurso
│       ├── Services/      # Lógica de negocio y acceso a datos
│       ├── Security/      # Configuración JWT
│       ├── Common/        # ProblemDetails, excepciones, claims
│       ├── TaskManager.Api.http  # Ejemplos para REST Client
│       └── Program.cs     # Composición de la aplicación
├── tests/
│   └── TaskManager.Api.Tests/  # 23 tests con WebApplicationFactory y SQLite in-memory
├── .github/workflows/ci.yml
├── .editorconfig          # Estilo y reglas de análisis
├── .gitattributes         # Fin de línea LF
├── Directory.Build.props  # net10.0, warnings como errores, análisis
├── dotnet-tools.json      # dotnet-ef como herramienta local
├── TaskManager.slnx       # Solución del SDK 10
├── .env.example
├── Dockerfile
├── docker-compose.yml
├── LICENSE
└── README.md
```

## Estado del proyecto

Hecho:

- [x] Registro y login con JWT (HS256) y contraseñas con PBKDF2-SHA256.
- [x] CRUD de tareas con aislamiento por propietario.
- [x] Marcar tarea como completada.
- [x] Filtros por estado y prioridad, búsqueda por texto y paginación.
- [x] Validación y errores en ProblemDetails.
- [x] Rate limiting en autenticación y health check con base de datos.
- [x] OpenAPI + Scalar UI.
- [x] Docker multi-stage, `docker compose` y CI en GitHub Actions.
- [x] Tests de integración con `WebApplicationFactory`.

Pendiente y limitaciones conocidas:

- [ ] Sin refresh tokens ni revocación de tokens: el token caduca y hay que volver a iniciar sesión.
- [ ] Sin roles ni permisos más allá del propietario de cada tarea.
- [ ] SQLite no está pensado para alta concurrencia de escritura; para producción conviene PostgreSQL.
- [ ] Sin demo pública alojada.
- [ ] Sin frontend incluido: la API está preparada para consumirse desde una app aparte.

## Licencia

Distribuido bajo licencia MIT. Consulta [LICENSE](LICENSE).

Lucas Santamaría — [github.com/Lucas-Santamria390](https://github.com/Lucas-Santamria390)
