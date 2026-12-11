# Transporte Forwarders API

Monolito modular ASP.NET Core .NET 10. Primera fase local: Identity, empresas, membresías, invitaciones, auditoría y registro de flota. Se mantienen /health y /api/v1/tracking/availability (el seguimiento real aún no está habilitado).

## Desarrollo local (sin Supabase Auth)

1. Crear una base PostgreSQL de desarrollo aislada, o usar el proyecto Supabase Free de desarrollo. No usar producción.
2. Configurar ConnectionStrings__Portal fuera del repositorio. Para Supabase usar TLS con validación de certificado y pool limitado; la API es el único acceso. El esquema tf no se expone por Data API.
3. Aplicar las migraciones de EF Core explícitamente: dotnet ef database update --project apps/api/TransporteForwarders.Api.csproj
4. Configurar ASPNETCORE_ENVIRONMENT=Development y ASPNETCORE_URLS=http://127.0.0.1:5080.
5. dotnet run --project apps/api/TransporteForwarders.Api.csproj --no-launch-profile
6. npm run dev:portal (localhost:3001). La API recibe solicitudes BFF del mismo origen mediante cookies HttpOnly; configurar Portal__Origin y PORTAL_ORIGIN si se usa otro dominio.

Solo para una base local llamada transfwd_dev en loopback, se pueden crear fixtures ficticios con el comando --provision-dev-fixtures y TF_DEV_FIXTURE_PASSWORD en la sesión. No se guardan contraseñas de fixtures en el repositorio. No hay seed automático ni registro público.

## Seguridad verificada en la base local

- Cookie de 8 horas sin extensión y revocación de sesiones al cerrar sesión.
- Hash de Identity, confirmación, lockout, respuesta genérica, límite de solicitudes y Turnstile obligatorio fuera de Development.
- Autorización por defecto y verificación de empresa en consultas de lectura; invitaciones solo por administradores autorizados y roles cliente.
- Invitaciones aleatorias de 256 bits, hash SHA-256, caducidad 24h, uso único transaccional y auditoría. No envían correos.
- BFF restringido a endpoints permitidos, origen exacto, cabecera antifalsificación, límite de cuerpo, timeout, no-store, sin acceso a PostgreSQL.
- Esquema privado tf, índices para permisos, correo único, FKs restrictivas. Las acciones auditadas no se editan mediante EF.

## Antes de producción (puerta de seguridad)

El servidor requiere Portal__AllowProductionAccess=true explícito, ConnectionStrings__Portal, Portal__Origin, Turnstile__Secret, Turnstile__Hostname y DataProtection__KeyPath. NO activar todavía. Antes del piloto: MFA para personal interno, proceso controlado de alta inicial de administrador y recuperación de contraseña, autorización de proveedores, TLS y reverse proxy confiable, claves de Data Protection cifradas en reposo y protegidas por permisos, cuenta DB runtime sin privilegios de migración ni UPDATE/DELETE sobre auditoría; Data API deshabilitada y permisos anon/authenticated revocados. Probar revocación y aislamiento después de migrar a Supabase. Turnstile_SITE_KEY en Next.js se configura como TURNSTILE_SITE_KEY; solo la clave pública llega al navegador.

## Siguiente fase
Tarifas comerciales versionadas, Get Quote y Spot Quote; pedidos, Tracking, dashboard real, operaciones y documentos privados. No hay datos operativos ficticios en el portal.
## Flota y pruebas
Operaciones tiene acceso a /flota para registrar tipos (capacidades en kg y m³) y unidades (placa normalizada única). API: GET/POST /api/v1/fleet/types, GET/POST /api/v1/fleet/vehicles, POST /api/v1/fleet/vehicles/{id}/blocks y GET /api/v1/fleet/availability. Los bloques de calendario se comprueban bajo bloqueo de fila de la unidad, dentro de una transacción. Las unidades inactivas, incompatibles o bloqueadas se excluyen de disponibilidad. Solo datos de prueba en desarrollo.

Para repetir las pruebas locales: establecer TF_DEV_FIXTURE_PASSWORD, levantar los servidores locales y ejecutar apps/api/scripts/Test-PortalLocal.ps1 en PowerShell 7. El script crea registros de prueba con prefijo TEST; no ejecutar contra producción. La migración HardenPrivateSchema revoca acceso público y define triggers de auditoría append-only.