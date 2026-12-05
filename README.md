# Resource Reservation Management

## Evaluación: un solo comando

Solo necesitas Docker con Compose v2 arrancado. Desde la raíz del repositorio:

```bash
docker compose up -d --build --wait
```

 Construye y levanta Frontend, API, Worker de notificaciones, PostgreSQL, RabbitMQ,  
Jaeger y pgAdmin. Las migraciones se aplican automáticamente. La primera ejecución  
puede tardar varios minutos mientras descarga las imágenes y compila.

| Servicio | URL / acceso |
| --- | --- |
| Frontend | http://localhost:5173 |
| Swagger (API) | http://localhost:5080/swagger |
| Estado de API y dependencias | http://localhost:5080/health |
| Worker / Hub SignalR | http://localhost:5081/health · `http://localhost:5081/hubs/bookings` |
| RabbitMQ Management | http://localhost:15672 · `guest` / `guest` |
| Jaeger (trazas) | http://localhost:16686 |
| pgAdmin (administración de PostgreSQL) | http://localhost:5050 · `admin@example.com` / `admin` |
| PostgreSQL (cliente SQL) | `localhost:5433` · base, usuario y contraseña: `bookings` |

En pgAdmin ya aparece el servidor **Bookings (Docker)**; al abrirlo, introduce
la contraseña `bookings`. En Jaeger, confirma o cancela una reserva y busca
el servicio `Bookings.Api` para ver la traza hasta el worker.
Las credenciales incluidas son para esta demo local.

Opcional: cargar reservas de ejemplo y consultar logs:

```bash
docker compose run --rm seed
docker compose logs -f api worker
```

Para detener todo conservando los datos:

```bash
docker compose down
```

## Estructura

```text
src/
  Bookings.Domain/                 Agregado, Value Objects, State y Specification
  Bookings.Application/
  Bookings.Infrastructure/
  Bookings.Api/
  Bookings.Contracts/
  Bookings.Observability/          Instrumentación compartida y propagación W3C
  Bookings.Notifications.Worker/
web/src/
  app/ components/ features/bookings/ lib/ pages/ test/
web/e2e/                         Flujo E2E con Playwright
tests/
  Bookings.ArchitectureTests/      Reglas de dependencia entre capas
scripts/                        Seed y ejecución E2E
.github/workflows/ci.yml
docker-compose.yml
docker-compose.e2e.yml
NuGet.Config
```

`features/bookings` agrupa el negocio, `components` la UI compartida y `lib`
el cliente HTTP, los errores y las fechas.

## Tecnologías

| Área | Stack |
| --- | --- |
| Backend | .NET 8, C# 12, ASP.NET Core, FluentValidation |
| Aplicación | DDD, CQRS y MediatR 12.4.1 (Apache-2.0) |
| Persistencia y eventos | PostgreSQL 16, EF Core/Npgsql, RabbitMQ.Client |
| Frontend | React 18, TypeScript strict, Vite, Tailwind CSS, SignalR |
| Navegación, datos y formularios | React Router, TanStack Query, React Hook Form y Zod |
| Observabilidad | OpenTelemetry, OTLP y Jaeger opcional |
| Tests | xUnit, NetArchTest, WebApplicationFactory, Testcontainers; Vitest, Testing Library y Playwright |

React facilita la composición y el tipado. El servidor es la fuente de verdad:
las acciones actualizan el cliente cuando la API confirma el cambio.

## Desarrollo local (opcional)

Requisitos: SDK de .NET 8, Node 24.15+ y Docker con Compose v2 arrancado.
Colima en macOS, ejecutar primero `colima start`.

Si tenías la demo Docker levantada, ejecuta `docker compose down` antes de usar
los mismos puertos en desarrollo. Comandos desde la raíz, salvo el frontal.
**API — terminal 1:**

```bash
docker compose up -d --wait postgres rabbitmq
dotnet restore Bookings.sln
dotnet run --project src/Bookings.Api --launch-profile http
```

**Worker — terminal 2:**

```bash
dotnet run --project src/Bookings.Notifications.Worker
```

**Frontend — terminal 3:**

```bash
cd web
npm ci
npm run dev
```

Con nvm, ejecutar `nvm install` y `nvm use` dentro de `web/` antes de `npm ci`.
Migraciones en Development, activado por el perfil `http`;
Worker aplica las suyas en el arranque.

Frontend, Swagger, RabbitMQ y PostgreSQL usan las mismas direcciones de la tabla
de evaluación.

### Configuración y API

En los `appsettings.json`: `ConnectionStrings:Bookings` (API),
`ConnectionStrings:Notifications` (Worker) y `RabbitMq:ConnectionString` (ambos).
Las variables .NET sustituyen `:` por `__`.

El frontal usa `VITE_API_BASE_URL` y `VITE_NOTIFICATIONS_HUB_URL` en
`web/.env.local` (ver `web/.env.example`); CORS se configura mediante
`Cors:AllowedOrigins` en API y Worker.

| Método | Endpoint | Resultado |
| --- | --- | --- |
| POST | `/api/bookings` | 201 y Location |
| GET | `/api/bookings` | items, page, pageSize y totalCount |
| GET | `/api/bookings/{id}` | Detalle o 404 |
| POST | `/api/bookings/{id}/confirm` | 200; 409 por solape; 422 por transición inválida |
| POST | `/api/bookings/{id}/cancel` | 200; 409 por concurrencia; 422 por transición inválida |

Listado: `resourceId` busca coincidencias parciales sin distinguir mayúsculas;
`from`/`to` filtran intervalos que intersectan. Admite `page`, `pageSize`
(máximo 100) y `sort`: `start`, `end`, `createdAt` o sus variantes con `-`.

Fechas: ISO 8601 con offset, persistidas en UTC y mostradas en hora local.
Los errores usan ProblemDetails con `code` y `errors` por campo en validación.
`X-Correlation-Id` llega a eventos y logs del Worker.
`/health` comprueba PostgreSQL y RabbitMQ y devuelve 503 si alguno falla.

Rutas SPA: `/bookings`, `/bookings/new` y `/bookings/:id`.
Filtros, orden y paginación se conservan en la URL.

### Actualización en tiempo real (SignalR)

El listado y el detalle se actualizan automáticamente cuando el Worker procesa
una confirmación o cancelación recibida de RabbitMQ. El flujo es:
API → reserva + Outbox → RabbitMQ → Worker → SignalR → frontend.

El Worker aloja el Hub en `/hubs/bookings`. Después de persistir la notificación,
emite `BookingChanged` con `eventId`, `bookingId`, `eventType` y el `payload`
original (`BookingConfirmedV1` o `BookingCancelledV1`). El frontend identifica
la reserva afectada e invalida las consultas del listado y del detalle para
obtener los datos actuales por HTTP, conservando filtros, orden y paginación.
Las operaciones rechazadas y los eventos que fallan al procesarse no generan
avisos de éxito. Si el Worker está parado, los eventos esperan en RabbitMQ.

El cliente reintenta la conexión y vuelve a consultar los datos al conectar o
reconectar para recuperar cambios perdidos durante un corte. El proxy Docker
permite WebSockets. Para comprobarlo, abre el listado en una pestaña y una reserva
en otra: al confirmarla o cancelarla, ambas vistas reflejan el estado sin recargar.

La difusión a navegadores conectados no es persistente; el ACK a RabbitMQ se envía
después de persistir y difundir. Una redelivery puede repetir el aviso sin duplicar
la notificación guardada. La demo usa una instancia del Worker; para varias réplicas
haría falta un backplane de SignalR o Azure SignalR Service.

## Datos de ejemplo

Con la demo Docker arrancada:

```bash
docker compose run --rm seed
```

O con API y Worker en desarrollo local, desde la raíz:

```bash
node scripts/seed.mjs
```

Crea un recurso `Sala Demo <sufijo>` nuevo y estas reservas para mañana, en UTC:

| Reserva | Horario | Estado inicial |
| --- | --- | --- |
| Confirmada | 10:00–11:00 | Confirmed |
| Solapada | 10:30–11:30 | Pending |
| Adyacente | 11:00–12:00 | Pending |

Buscar `Sala Demo` en la UI: confirmar la solapada devuelve 409 y conserva Pending;
la adyacente puede confirmarse. El Worker registra la primera notificación.

## Arquitectura y eventos

```mermaid
flowchart LR
    Web["React / Vite"] -->|HTTP| API["Bookings.Api"]
    API --> App["Bookings.Application"]
    API --> Infra["Bookings.Infrastructure"]
    App --> Domain["Bookings.Domain"]
    Infra -. implementa puertos .-> App
    Infra --> PG["PostgreSQL: booking / notifications"]
    Infra --> MQ["RabbitMQ"]
    Infra -. contratos V1 .-> Contracts["Bookings.Contracts"]
    MQ --> Worker["Notifications.Worker"]
    Worker -. contratos V1 .-> Contracts
    Worker --> PG
    Worker -->|SignalR| Web
```

Domain no depende de infraestructura; Application solo referencia Domain.
El Worker referencia Contracts y Observability; esta última comparte configuración
y propagación de trazas con API e Infrastructure.

Unit of Work guarda reserva y Outbox en una transacción. Cada 2 s, el publicador
lee pendientes con `FOR UPDATE SKIP LOCKED` y los marca tras el publisher confirm.
Reintenta con espera exponencial hasta 60 s; la API puede confirmar con el broker caído.

La entrega es al menos una vez. El Worker deduplica por `EventId` único en
`notifications.notifications`, difunde el evento por SignalR y envía el ACK.
Solo una inserción nueva genera el log. La persistencia tiene 3 intentos
(esperas de 1 y 2 seg), tras los cuales el mensaje va a la DLQ; los mensajes
inválidos van directamente. Se configura en `RabbitMq` del Worker.

```mermaid
sequenceDiagram
    participant UI as React
    participant API as API / Application
    participant DB as PostgreSQL
    participant Pub as Publicador Outbox
    participant MQ as RabbitMQ
    participant W as Worker
    UI->>API: POST /api/bookings/{id}/confirm
    API->>API: ConfirmBookingCommand y Booking.Confirm()
    API->>API: Handler: BookingConfirmed a BookingConfirmedV1
    API->>DB: Unit of Work: reserva + Outbox, commit único
    API-->>UI: 200 Confirmed
    Pub->>DB: Leer pendientes con bloqueo
    Pub->>MQ: Publicar evento persistente
    par Publicador
        MQ-->>Pub: Publisher confirm
        Pub->>DB: Marcar procesado y commit
    and Consumidor
        MQ->>W: BookingConfirmedV1
        W->>DB: Insertar notificación o detectar duplicado
        DB-->>W: Resultado persistido
        W->>W: Log solo si es nueva
        W-->>UI: SignalR BookingChanged con tipo y payload del evento
        UI->>API: Refrescar listado y detalle afectados
        W-->>MQ: ACK
    end
```

La cancelación sigue el mismo flujo con `BookingCancelledV1`.

### Topología de RabbitMQ

| Elemento | Tipo / binding |
| --- | --- |
| `bookings.events` | Exchange topic |
| `bookings.notifications` | Cola; `booking.confirmed.v1` y `booking.cancelled.v1` |
| `bookings.events.dlx` | Exchange direct para rechazos |
| `bookings.notifications.dlq` | Cola de error; `bookings.notifications.failed` |

Exchanges y colas son durables; los mensajes son persistentes.
La publicación usa mandatory y publisher confirms.

### Trazas distribuidas

La demo Docker ya envía las trazas de API y Worker a Jaeger. Para desarrollo local:

```bash
docker compose up -d --wait jaeger

# En las terminales de API y Worker, antes de arrancarlos:
export OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
export OTEL_EXPORTER_OTLP_PROTOCOL=grpc
```

Arrancar o reiniciar API y Worker con las variables en ambas terminales.
Confirmar una reserva y buscar el servicio `Bookings.Api` en 
[Jaeger](http://localhost:16686): la traza contiene la petición HTTP,
la publicación en RabbitMQ y el procesamiento en `Bookings.Notifications.Worker`.

## Tests

Con Docker arrancado y las dependencias instaladas, desde la raíz:

```bash
dotnet test Bookings.sln -m:1
npm --prefix web test
npm --prefix web run build
```
`-m:1` limita el consumo de recursos. Los tests de arquitectura se ejecutan sin Docker:

```bash
dotnet test tests/Bookings.ArchitectureTests
```

Verifican Domain y Contracts limitados a la BCL; Application solo hacia Domain;
Observability sin dependencias de negocio; Infrastructure sin API/Worker;
y Worker solo hacia Contracts/Observability entre nuestros proyectos.

Si Testcontainers no detecta Docker con Colima:

```bash
export DOCKER_HOST="unix://${HOME}/.colima/default/docker.sock"
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
```

### E2E y CI

```bash
cd web
npx playwright install chromium
npm run test:e2e
```
Informe con `npm run test:e2e:report` desde `web/`.

GitHub Actions ejecuta build, tests de backend/frontend y E2E en cada PR y push
a `main` o `develop`.
