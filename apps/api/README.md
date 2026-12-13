# Transporte Forwarders API

Monolito modular ASP.NET Core .NET 10. Primera fase local: Identity, empresas, membresías, invitaciones, auditoría y registro de flota. Incluye pedidos, hitos, seguimiento público bajo configuración explícita y métricas por rol.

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
- Autorización por defecto y verificación de empresa en consultas de lectura; invitaciones solo por Administrador interno a la cuenta única de empresa.
- Invitaciones aleatorias de 256 bits, hash SHA-256, caducidad 24h, uso único transaccional y auditoría. No envían correos.
- BFF restringido a endpoints permitidos, origen exacto, cabecera antifalsificación, límite de cuerpo, timeout, no-store, sin acceso a PostgreSQL.
- Esquema privado tf, índices para permisos, correo único, FKs restrictivas. Las acciones auditadas no se editan mediante EF.

## Antes de producción (puerta de seguridad)

El servidor requiere Portal__AllowProductionAccess=true explícito, ConnectionStrings__Portal, Portal__Origin, Turnstile__Secret, Turnstile__Hostname y DataProtection__KeyPath. NO activar todavía. Antes del piloto: MFA para personal interno, proceso controlado de alta inicial de administrador y recuperación de contraseña, autorización de proveedores, TLS y reverse proxy confiable, claves de Data Protection cifradas en reposo y protegidas por permisos, cuenta DB runtime sin privilegios de migración ni UPDATE/DELETE sobre auditoría; Data API deshabilitada y permisos anon/authenticated revocados. Probar revocación y aislamiento después de migrar a Supabase. Turnstile_SITE_KEY en Next.js se configura como TURNSTILE_SITE_KEY; solo la clave pública llega al navegador.

## Flota y pruebas
Operaciones tiene acceso a /flota para registrar tipos (capacidades en kg y m³) y unidades (placa normalizada única). API: GET/POST /api/v1/fleet/types, GET/POST /api/v1/fleet/vehicles, POST /api/v1/fleet/vehicles/{id}/blocks y GET /api/v1/fleet/availability. Los bloques de calendario se comprueban bajo bloqueo de fila de la unidad, dentro de una transacción. Las unidades inactivas, incompatibles o bloqueadas se excluyen de disponibilidad. Solo datos de prueba en desarrollo.

Para repetir las pruebas locales: establecer TF_DEV_FIXTURE_PASSWORD, levantar los servidores locales y ejecutar apps/api/scripts/Test-PortalLocal.ps1 en PowerShell 7. El script crea registros de prueba con prefijo TEST; no ejecutar contra producción. La migración HardenPrivateSchema revoca acceso público y define triggers de auditoría append-only.
## Tarifas y cotización estándar
Operaciones registra tarifas en /tarifas: origen/destino (incluye localidad y país para evitar ambigüedad), tipo de vehículo, importe por viaje, PEN/USD, vigencia y condiciones comerciales explícitas, incluyendo tratamiento tributario. No se presupone una regla de IGV, descuento, recargo ni conversión monetaria. El registro es inmutable salvo el retiro auditado; para reemplazarlo, retirar y registrar una nueva versión. Una tarifa activa por ruta, tipo y moneda, incluso si venció, para impedir solapamientos ambiguos.

GET /api/v1/quotes/tariffs, POST /api/v1/quotes/tariffs y POST /api/v1/quotes/tariffs-retire requieren Operaciones. GET /api/v1/quotes/routes y POST /api/v1/quotes/estimate requieren una membresía empresarial activa u Operaciones. La búsqueda exige peso y volumen positivos, ruta exacta normalizada y ventana de fechas de recojo/entrega en hora peruana (UTC-5), hasta 90 días hacia adelante. Considera capacidad, unidad y tipo activos, estado disponible, ausencia de bloqueos de calendario y tarifa válida para toda la ventana. Los importes vienen del servidor y son referenciales, no una oferta confirmada; no se devuelven placas, IDs de unidades ni información de otros clientes. Si no coincide una tarifa y unidad, se indica revisión comercial. La consulta de estimaciones por sí sola no guarda solicitudes ni reserva unidades.

La migración RouteTariffs solo añade la tabla privada tf.route_tariffs. Aplicarla explícitamente a desarrollo antes de arrancar la API; no activar producción ni introducir tarifas reales sin las reglas aprobadas por Comercial.
## Flujo de cotización y pedido
- GET/POST /api/v1/quotes/requests: listado paginado por empresa y creación idempotente por usuario. La empresa se deriva de membresía activa; no se acepta un company_id del navegador. Una tarifa seleccionada se valida y copia en el servidor. También se permite solicitar revisión sin tarifa.
- POST /api/v1/quotes/requests-edit: edita una solicitud pendiente/rechazada o una oferta vencida; se exige versión actual y se vuelve a calcular o retirar la estimación anterior. Solo la cuenta activa de la empresa u Operaciones.
- POST /api/v1/quotes/requests-review: Operaciones aprueba un importe, moneda, modelo, condiciones y plazo explícitos, o rechaza con motivo. No reserva aún. POST /api/v1/quotes/requests-accept: la cuenta activa de la empresa acepta la oferta vigente.
- POST /api/v1/quotes/requests-convert: Operaciones convierte únicamente una oferta vigente aceptada. Bloquea solicitud y unidad en orden consistente, revalida capacidad/calendario, crea reserva y pedido con secuencia TF y copia condiciones aprobadas en una sola transacción. Un reintento devuelve el código ya creado; no duplica pedido ni reserva.
- GET /api/v1/quotes/orders: listado por empresa u Operaciones. No incluye placa, identificador de unidad ni credenciales públicas. POST /api/v1/quotes/orders-edit: Operaciones completa datos logísticos de un pedido registrado (descripción, referencias, remitente, destino, direcciones, bultos). No modifica precio, ruta, fechas, capacidad ni reserva; los siguientes hitos tendrán transiciones específicas.
- Las versiones optimistas rechazan cambios obsoletos; las operaciones registran snapshots antes/después en workflow_events, protegida contra UPDATE/DELETE/TRUNCATE, además de auditoría. La base de producción permanece bloqueada hasta cumplir la puerta de seguridad. Las pruebas locales generan datos ficticios TEST y conservan el historial; no usar cuentas reales.

Aplicar la migración QuoteWorkflow con EF Core en la base local y ejecutar Test-QuoteWorkflowLocal.ps1 para repetir las pruebas con TF_DEV_FIXTURE_PASSWORD.
## Una cuenta por empresa
Los roles son Cliente, Operaciones y Administrador. El cliente tiene una sola membresía activa y no puede invitar otros usuarios. Administrador gestiona el acceso desde /empresas/[id]: genera una invitación temporal, desactiva o reactiva una cuenta sin borrar historial. Si existe acceso activo, no se emite otra invitación. Una nueva invitación invalida cualquier código pendiente. La aceptación se realiza en /activar; no se envían correos automáticamente y el código no se guarda en texto plano. Todos los caminos de asignación bloquean la fila de empresa y los índices únicos parciales protegen ante concurrencia.

La migración SingleCompanyAccount rechaza empresas o usuarios con múltiples membresías activas, para no elegir automáticamente una cuenta real. Antes de aplicarla fuera del entorno de prueba, el administrador debe confirmar qué cuenta conservar y desactivar las demás de forma auditada. Normaliza el antiguo rol CustomerAdministrator y revoca invitaciones pendientes. La baja de una cuenta invalida sus sesiones y mantiene los pedidos, solicitudes e historial asociados a la empresa.
## PWA para conductores
Rol Driver separado del Cliente, Operaciones y Administrador. Operaciones/Administrador emite invitaciones individuales de 24 horas desde /conductores; el conductor define su contraseña en /conductor/activar. Los tokens son hashes de un solo uso; no se envían correos ni se almacenan claves. El acceso se revoca mediante SecurityStamp al desactivar al conductor.

Operaciones prepara el pedido (Solicitud registrada -> Servicio confirmado -> Recojo programado) y asigna un conductor activo desde Seguimiento, sin solapar sus fechas o viajes en curso. La aplicación /conductor/inicio muestra automáticamente el viaje activo/elemento más próximo; el conductor solo puede avanzar Recogido → En camino → Entregado, después de que Operaciones asigne la unidad. Los viajes que ya estaban En destino pueden pasar a Entregado. No acepta estados arbitrarios; valida propietario, versión, conductor activo, fecha y unidad. Al entregar, libera la reserva dentro de la transacción. La reasignación exige motivo; la incidencia registra una nota auditada sin alterar el hito. El cliente consulta la línea de tiempo de su empresa, sin notas internas.

La PWA usa manifest, iconos e instalación en Android/iOS según navegador; el service worker solo guarda una página pública de desconexión, nunca credenciales, rutas privadas ni respuestas de API. No hay avance offline: se muestra error explícito, se consulta de nuevo antes de reintentar. La instalación desde teléfonos reales requiere HTTPS y despliegue autorizado; localhost es solo desarrollo. El subdominio conductor.transfwd.pe podrá configurarse después, con origen/cookies/Turnstile revisados; no abrirlo todavía. Pruebas: ejecutar apps/api/scripts/Test-DriverLocal.ps1 con TF_DEV_FIXTURE_PASSWORD contra los servidores locales. Crea registros TEST, comprueba aislamiento, reasignación tras revocar acceso, estados y recursos instalables.

## Seguimiento público y métricas
- En desarrollo, aplicar PublicOrderTracking y arrancar la API con Tracking__Enabled=true para probar. Fuera de desarrollo, el seguimiento público requiere además un origen HTTPS en Tracking__WebOrigin y un widget de Turnstile de ese host (Tracking__TurnstileHostname y Tracking__TurnstileSecret, acción public-tracking). El portal de usuarios conserva su propia configuración de Turnstile. La web pública consulta mediante su ruta del mismo origen /api/tracking. Configurar en apps/web TRACKING_API_URL, TRACKING_WEB_ORIGIN y TRACKING_TURNSTILE_SITE_KEY para producción. La clave del pedido viaja en el cuerpo de la solicitud y queda en memoria durante la consulta.
- Operaciones consulta GET /api/v1/orders/{code}/tracking-credential y usa POST /rotate o /revoke sobre esa ruta con la versión devuelta por GET. La primera versión esperada es cero. La clave aleatoria se muestra solo al emitirla, vence a los 30 días y se guarda como hash. Su rotación y revocación se auditan sin guardar la clave.
- POST /api/v1/tracking/lookup recibe code, key y turnstileToken. Devuelve únicamente el código, el estado, los tres hitos públicos cuando existan, fechas generales y la ruta de soporte. Ejecutar Test-DriverLocal.ps1 -PublicTracking para probar credenciales, aislamiento y estados contra la API local.
- GET /api/v1/dashboard/metrics devuelve datos según el rol de la sesión. Los clientes solo ven agregados de su empresa. Las entregas cuentan una vez en el mes actual, según la fecha del hito en hora de Lima. Operaciones ve carga por atender y flota disponible al momento de consultar. Administración ve empresas activas, usuarios habilitados, roles y auditoría del mes.

## Cotización Spot
- Operaciones lista, publica y retira alternativas con GET /api/v1/quotes/spot-opportunities, POST /spot-publish y POST /spot-withdraw sobre /api/v1/quotes. Cada alternativa indica un destino exacto, una ventana de días, fecha de vencimiento y capacidad máxima. El origen y la unidad se derivan de un pedido base confirmado.
- Una empresa activa busca con POST /api/v1/quotes/spot-search e inicia solicitud con POST /api/v1/quotes/spot usando opportunityId y details. La búsqueda filtra por ruta, días, capacidad y disponibilidad. El resultado no incluye empresa, código del viaje base, unidad, conductor ni precio. Solicitar o aceptar una oferta no reserva flota.
- Operaciones registra el importe y condiciones mediante la aprobación comercial existente. La conversión exige aceptación vigente, entrega del viaje base y disponibilidad de la misma unidad. Se bloquean pedido base y unidad dentro de la transacción; se consume una sola alternativa y se retiran las otras del mismo viaje. Queda registro de quién publicó, retiró o convirtió. El piloto utiliza una unidad por pedido Spot, con fechas completas y sin consolidación de cargas ni descuento automático.
- Aplicar SpotQuoteOpportunities a PostgreSQL de desarrollo. Test-SpotQuoteLocal.ps1 prueba datos privados, ventanas, permisos, precio y dos conversiones simultáneas de la misma unidad con cuentas de prueba. La pantalla de Cotización Spot permite buscar y solicitar al cliente y publicar y retirar oportunidades a Operaciones.

## Cambios de pedido y documentos privados

Desde el detalle de Seguimiento, el cliente puede pedir un cambio de referencia o dirección antes del recojo. Operaciones puede aprobar, rechazar o pedir información. La aprobación comprueba el estado y el dato original, y guarda el cambio junto con su historial en una sola transacción.

Operaciones carga y revisa archivos PDF, JPEG o PNG de hasta 4 MiB. El cliente solo accede a documentos aprobados que Operaciones compartió con su empresa. El bucket R2 debe ser privado. En producción configurar Documents__Enabled, Documents__R2AccountId, Documents__R2Bucket, Documents__R2AccessKeyId, Documents__R2SecretAccessKey, Documents__ClamAvHost y, si corresponde, Documents__ClamAvPort. Usar credenciales limitadas al bucket y un ClamAV accesible desde la red privada de la API, con firmas actualizadas. Una caída del escáner impide nuevas cargas. El enlace firmado de R2 vence a los tres minutos. Archivar evita emitir enlaces nuevos; los ya emitidos conservan su vigencia hasta que expiren.

Para la prueba local, habilitar Documents__Enabled=true en Development y configurar Documents__LocalRoot fuera del directorio de la aplicación. Ese modo permite probar el flujo sin R2 ni antivirus. Ejecutar apps/api/scripts/Test-OrderRecordsLocal.ps1 con TF_DEV_FIXTURE_PASSWORD y servidores locales activos. Aplicar la migración OrderChangesAndDocuments antes de iniciar la API.

## Cambios operativos y disponibilidad de la API

Operaciones puede cancelar y liberar la reserva antes del recojo. La reprogramación antes del recojo comprueba el calendario, actualiza la reserva, pide reasignar al conductor y retira las oportunidades Spot que dependían del calendario anterior. La reprogramación de un pedido Spot requiere revisión comercial. Operaciones puede resolver incidencias y corregir el último hito de recojo o tránsito. La corrección conserva el historial y ajusta la vista pública. La entrega confirmada sigue siendo terminal. Todas estas acciones guardan el motivo y el usuario.

Para probar los flujos nuevos, arrancar apps/web en el puerto 3000 y ejecutar apps/api/scripts/Test-DriverLocal.ps1 -PublicTracking -OrderExceptions -WebProxy con la API y el portal en desarrollo.

Usar /health para comprobar el proceso y /ready para comprobar PostgreSQL. Cuando un proxy de confianza termina TLS, configurar su dirección inmediata como Proxy__KnownAddresses__0. La API solo acepta de esos proxies el esquema indicado de la conexión. Queda por probar el control de solicitudes con la red de despliegue real.


## Segundo factor para personal interno

En local, usar una base aislada transfwd_mfa_dev en loopback, aplicar StaffAuthenticator y activar Portal__RequireStaffMfa=true. Crear las cuentas ficticias con --provision-dev-fixtures. La consola local emite un código de activación de un solo uso para la cuenta indicada en StaffMfa__Email con --issue-staff-mfa. Entregar ese código por un canal privado. La cuenta debe pertenecer a Administrador u Operaciones. --replace-staff-mfa es un reinicio explícito para cuentas ficticias: invalida sesiones, el autenticador anterior y sus códigos. El perfil comercial y el conductor mantienen el acceso habitual.

La contraseña correcta emite una sesión provisional de cinco minutos, separada de la sesión principal. El alta muestra el QR una sola vez y entrega diez códigos de respaldo después de verificar el primer código de la app. La API cifra la clave con Data Protection, registra la última ventana usada y guarda hashes de los códigos de respaldo. Un código de respaldo usado se elimina dentro de la misma transacción. Activación, uso de respaldo e intentos fallidos se auditan sin incluir los códigos.

Para repetir la verificación, ejecutar apps/api/scripts/Test-StaffMfaLocal.ps1 con el portal en localhost:3001, TF_DEV_FIXTURE_PASSWORD y ConnectionStrings__Portal apuntando a transfwd_mfa_dev. El primer ensayo requiere cuentas sin enrolar. La opción -ReplaceExisting reinicia ambos autenticadores solo dentro de esa base ficticia. Antes del piloto falta habilitar un proceso de alta y reemplazo controlado para personal real y asegurar el almacenamiento de las claves de Data Protection.


## Recuperación de contraseña en local

En la API de desarrollo, activar PasswordRecovery__DevelopmentMailbox=true y aplicar la migración PasswordRecovery. En el portal local, activar PORTAL_ENABLE_LOCAL_RECOVERY=true. Configurar Portal__Origin y PORTAL_ORIGIN con la misma dirección local. El buzón solo acepta cuentas ficticias @example.invalid en una base de desarrollo de loopback. No realiza envíos externos.

Para leer el último enlace vigente, ejecutar --read-dev-password-recovery desde la consola de desarrollo con PasswordRecovery__Email y la misma configuración de base, origen y Data Protection que usa la API. El enlace se guarda cifrado para este buzón. El hash del código, su vencimiento y la versión de seguridad de la cuenta se comprueban en base. El cambio de contraseña consume el enlace, revoca las sesiones anteriores y conserva el autenticador y los códigos de respaldo.

La suite apps/api/scripts/Test-PasswordRecoveryLocal.ps1 usa la base dedicada transfwd_recovery_dev con las cuentas ficticias de --provision-dev-fixtures. Configurar Portal__RequireStaffMfa=true para la prueba de personal. Usar -ReplaceExistingMfa para repetir sobre las mismas cuentas ficticias. La recuperación sigue activa en el buzón local. El envío real permanece desactivado hasta que se verifique el dominio y se configure el entorno de ensayo.

### Resend para recuperación

ResendPreview se habilita solo en Development con PasswordRecovery__DevelopmentMailbox=true y PasswordRecovery__ResendPreview=true. La misma API construye el correo y procesa la cola, pero el transporte local valida la solicitud sin establecer ninguna conexión con Resend. El lector local conserva el enlace para probarlo. Test-ResendRecoveryPreview.ps1 comprueba la cola en la base transfwd_recovery_dev con la API local en 5084 y un psql explícito.

Para el envío real futuro, verificar un subdominio propio como auth.transfwd.pe en Resend. Añadir en el proveedor DNS los registros TXT de DKIM, TXT de SPF y MX del Return-Path con los nombres, valores y prioridad que muestre Resend. Configurar solo envío y desactivar el seguimiento de clics para estos enlaces.

En la API, el envío real exige PasswordRecovery__ResendEnabled=true fuera de Development, PasswordRecovery__ResendFrom, PasswordRecovery__ResendApiKey con permiso de envío, y Portal__Origin HTTPS. Mantener la clave de Resend solo en los secretos del servidor. En el portal de producción, activar PORTAL_ENABLE_PASSWORD_RECOVERY=true y TURNSTILE_SITE_KEY. La API verifica la acción password-recovery mediante la configuración Turnstile existente. Mantener el acceso de producción bloqueado hasta completar el ensayo autorizado.

La cola se guarda junto con el enlace de un solo uso. Reintenta fallos temporales con la misma clave de idempotencia, limpia la carga cifrada al completar o descartar, y guarda únicamente el resultado en auditoría. Un estado aceptado por Resend todavía requiere verificar la entrega en el entorno de ensayo.
