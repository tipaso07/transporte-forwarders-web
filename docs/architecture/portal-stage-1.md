# Portal logístico — etapa 1
Fecha: 2026-12-10 · Diseño técnico y funcional inicial (pendiente de validación operativa)

## 1. Alcance y decisiones
Mantener el monorepo: apps/portal (Next.js), apps/api (ASP.NET Core .NET 10), apps/web (seguimiento público). La API es el único acceso a los datos empresariales. PostgreSQL alojado inicialmente en Supabase, EF Core para persistencia, ASP.NET Core Identity para autenticación y roles. Supabase Auth, SDK de acceso desde el navegador, Data API y Storage de Supabase quedan fuera de alcance. R2 privado para archivos, Turnstile para anti-bots, Resend para correos transaccionales, Sentry para monitoreo con filtrado de datos personales. No activar proveedores de pago ni enviar mensajes de prueba en esta fase de diseño.

La etapa 1 entrega un piloto de carga terrestre: acceso privado, empresas y usuarios, flota registrada, cotización estándar y Spot Quote, métricas, pedidos e hitos auditados, consulta pública limitada, operaciones, documentos y solicitudes de cambio. No incluye GPS en tiempo real, facturación, aplicaciones móviles nativas, optimización automática de rutas, integración ERP ni métricas avanzadas.

## 2. Arquitectura propuesta
```text
Navegador  -> portal.transfwd.pe (Next.js / BFF) -> API ASP.NET Core
           -> transfwd.pe/seguimiento (Next.js) -> consulta pública API
                                                  |
                         PostgreSQL (Supabase) <- EF Core e Identity
                         R2 privado             <- API autoriza y firma GET
                         Turnstile              <- API valida token
                         Resend                 <- API / cola transaccional
                         Sentry                 <- API y frontend (sin datos sensibles)
```

El BFF (backend para frontend) de Next.js reenvía las llamadas de sesión a la API desde el mismo origen; no guarda credenciales ni accede a PostgreSQL. Identity maneja usuarios, hash de contraseña, roles y tokens de recuperación. Preferir cookies de sesión HttpOnly, Secure, SameSite=Lax, sin tokens en localStorage; protección CSRF para escritura, validación del origen, expiración y revocación. Persistir claves de protección de datos de ASP.NET Core fuera de contenedores efímeros y rotarlas. El navegador nunca recibe conexión DB, claves de R2 ni de Resend. API con autorización por defecto, salud pública sin diagnósticos, CORS restrictivo si llega a necesitarse, TLS y limitación de solicitudes.

Separar ambientes y credenciales: local, Supabase Free de desarrollo, producción independiente Supabase Pro. Acceso a PostgreSQL desde API con usuario de privilegio mínimo, conexión TLS y pool acotado. Las migraciones EF se ejecutan con credencial de migración separada; no se aplican automáticamente al arrancar producción. Usar un esquema de aplicación privado (p. ej. tf), deshabilitar Data API si no se usa, revocar permisos de anon/authenticated/PUBLIC sobre objetos privados. RLS se considera defensa adicional solo con contexto de tenant correctamente establecido por API; no sustituye el control de acceso de ASP.NET ni usa Supabase Auth. Probar restauración de backups antes del piloto.

## 3. Roles y permisos
Una empresa cliente tiene **una única cuenta activa**, asignada a su responsable de acceso. No existe un administrador de cliente ni subcuentas. No compartir contraseñas; si cambia el responsable, el administrador interno desactiva la cuenta anterior y genera una invitación para la nueva, conservando cotizaciones, pedidos e historial de la empresa.

| Acción | Cliente | Operaciones | Administrador |
|---|---|---|---|
| Cotizar y aceptar ofertas de su empresa | Sí | Cotizar para revisión y aprobar | No por defecto |
| Ver pedidos e historial de su empresa | Sí | Empresas autorizadas | Según permiso de lectura |
| Crear pedidos y registrar transiciones | No | Sí | No por defecto |
| Gestionar flota, tarifas, documentos e incidencias | No | Sí | No por defecto |
| Gestionar empresas y su cuenta única | No | No | Sí |

La pertenencia activa se valida en cada operación. La cuenta se vincula a una empresa sin aceptar un identificador de empresa del navegador. Índices únicos parciales garantizan una membresía activa por empresa y por usuario. Solo Administrador emite invitaciones de un uso (24 horas), reemplaza una pendiente, desactiva o reactiva el acceso; la revocación invalida sesiones. No hay alta pública. Los pedidos permanecen asociados a la empresa aunque cambie su cuenta. No se infieren permisos operativos del rol Administrador.

## 4. Modelo relacional propuesto
Identificadores internos UUID (no se exponen como sustituto de las comprobaciones de acceso), timestamps timestamptz en UTC y presentación America/Lima. Las columnas created_at/updated_at/created_by de entidades mutables son obligatorias según corresponda. FKs no permiten eliminar historial en cascada. Desactivar usuarios/empresas, no borrarlos cuando tengan operación histórica. Valores numéricos no negativos (kg y m³ con decimal, bultos entero). El código visible TF-000001 se genera con secuencia DB de forma transaccional, UNIQUE; pueden existir saltos.

| Tabla | Campos esenciales | Relaciones / restricciones |
|---|---|---|
| companies | id, legal_name, trade_name, country_code, tax_id, contact_email, contact_phone, is_active | UNIQUE(country_code,tax_id) cuando corresponda |
| identity_users | tablas Identity, id UUID, full_name, is_active | correo normalizado único, hash y security stamp gestionados por Identity |
| company_memberships | company_id, user_id, role, is_active, invited_at, joined_at | UNIQUE(company_id,user_id); UNIQUE parcial por empresa y usuario cuando is_active; rol Cliente únicamente |
| identity_roles / identity_user_roles | roles internos Operaciones, Administrador | Identity, políticas nombradas; verificar membresía si usuario actúa como cliente |
| company_invitations | id, company_id, normalized_email, role, token_hash, expires_at, accepted_at, invited_by | token de un solo uso, nunca en texto plano |
| orders | id, code, company_id, service_type (FCL/LCL), current_status, client_reference, purchase_order, guide_reference, cargo_description, packages_count, weight_kg, volume_m3, pickup_scheduled_at, pickup_actual_at, delivery_scheduled_at, delivery_actual_at, created_at, created_by, updated_at, version | company_id FK; UNIQUE(code); fechas y versión para concurrencia; status inicial SolicitudRegistrada |
| order_stops | id, order_id, kind (pickup/delivery), party_name, address, locality, country, contact_name, contact_phone | UNIQUE(order_id,kind) en MVP; datos privados; snapshot para conservar histórico |
| vehicles | id, plate, model, is_active | placa normalizada única cuando aplique |
| drivers | id, full_name, contact_phone, is_active | datos privados, acceso restringido |
| order_assignments | id, order_id, vehicle_id nullable, driver_id nullable, plate_snapshot, driver_snapshot, assigned_at, released_at, assigned_by | máximo una asignación activa por pedido; conservar cambios |
| order_status_events | id, order_id, previous_status nullable, new_status, event_at, recorded_at, actor_user_id, internal_comment, public_note nullable | append-only; primer evento al crear pedido; no exponer actor ni comentario interno en público |
| order_incidents | id, order_id, type, severity, description, status, opened_at, opened_by, resolved_at, resolved_by, resolution | incidentes pueden coexistir; vincular transición Incidencia si corresponde |
| order_comments | id, order_id, author_user_id, body, visibility (internal/client), created_at | comentario interno por defecto; sin edición silenciosa |
| order_tracking_credentials | order_id, secret_hash, created_at, expires_at nullable, revoked_at nullable, version | clave aleatoria de alta entropía, hash seguro, rotación/revocación auditada |
| documents | id, order_id, company_id, category, filename, content_type, size_bytes, object_key, sha256, visibility, upload_status, uploaded_by, created_at, supersedes_id nullable | FK compuesta orden/empresa; objeto R2 privado, key opaca única; solo disponibles descargables |
| change_requests | id, order_id, company_id, requested_by, category, requested_change, reason, state, created_at, resolved_by, resolution, resolved_at, version | FK compuesta orden/empresa; pendiente, en revisión, requiere información, aprobada, rechazada, retirada |
| change_request_events | id, request_id, event_type, actor_user_id, comment, event_at | append-only; aprobación aplica cambios autorizados y registra auditoría en transacción |
| audit_events | id, actor_user_id nullable, company_id nullable, action, resource_type, resource_id, occurred_at, correlation_id, safe_metadata | append-only; no contraseñas, claves, tokens, documentos ni URL firmadas |
| notification_outbox | id, event_type, recipient_ref, payload_minimal, created_at, attempts, next_attempt_at, sent_at, last_error_code | solo cuando se habilite Resend; idempotencia, reintentos y sin secretos |

Índices iniciales: orders(company_id,created_at DESC,id), orders(company_id,current_status,created_at DESC), orders(current_status,pickup_scheduled_at), unique orders(code), eventos(order_id,event_at,id), documentos(order_id,created_at), solicitudes(company_id,state,created_at) y (order_id,created_at), membresía(user_id,is_active), auditoría(company_id,occurred_at DESC), outbox(next_attempt_at) parcial para pendientes. Indexar FK según consultas reales; revisar EXPLAIN con datos representativos antes de agregar más.

## 5. Estado e historial
Flujo normal:
Solicitud registrada → Servicio confirmado → Recojo programado → Unidad asignada → Carga recogida → En tránsito → En destino / en reparto → Entregado.

Incidencia: estado operativo excepcional, conserva fase anterior en historial; Operaciones registra motivo, documenta resolución y vuelve al estado anterior o avanza mediante transición válida. Cancelado: terminal, requiere motivo; propuesta: permitido antes de Carga recogida; después requiere flujo especial de incidencia y decisión operativa, pendiente de confirmar. Entregado: terminal; corrección posterior mediante anotación auditada, no alteración de eventos previos. Saltos sobre hitos requieren motivo y permiso explícito a validar con operaciones. No exponer un endpoint PATCH genérico de current_status.

API valida transiciones; guarda actualización de estado, evento, versión y auditoría en una única transacción. Si dos operadores editan simultáneamente, el segundo recibe 409 y recarga. event_at puede ser la fecha real informada y recorded_at la fecha de registro; auditoría registra ambas. En la consulta pública solo se devuelven eventos publicables, estado y fechas generales; nunca nombre de conductor, placa, empresa, ubicación exacta, dirección, comentarios internos, credenciales, documento o identificador interno.

Código + clave específica del pedido: POST con JSON (nunca clave en URL), Turnstile validado en servidor cuando corresponda, límites por IP/código, respuestas genéricas ante inexistente o clave inválida, Cache-Control: no-store, comparación del hash con rutina segura, rotación y revocación. El código secuencial no es secreto. La clave se muestra al operador una sola vez al generarla y se comparte por canal autorizado; no se inicia envío masivo.

## 6. Pantallas etapa 1
Diseño del portal distinto a la landing comercial: aplicación operativa en blanco, azul marino y azul institucional, tablas claras, texto Inter/Poppins legible de 16 px, formularios 16 px, controles táctiles 44 px, incrementos de jerarquía, contraste y foco visible. Sidebar en PC, menú móvil con navegación por permisos, encabezado con empresa, perfil y salir. En móvil las tablas se transforman en tarjetas o listas; filtros y acciones conservan funcionalidad. La pantalla de login mantiene la identidad existente, no fotos decorativas en toda vista operativa. Estados no se comunican solo mediante color.

| Ruta propuesta | Pantalla | Información/acción principal |
|---|---|---|
| / | Login | Usuario/correo, contraseña con ojo, ingresar, recuperar acceso, volver al sitio web |
| /recuperar-acceso, /restablecer, /activar | Cuenta | Recuperación e invitación; tokens de un uso, mensajes neutros |
| /dashboard | Inicio cliente | En tránsito, programados, entregados, últimas actualizaciones, acceso a pedidos |
| /pedidos | Mis pedidos | Buscar código/referencia, estado, rango de fechas, paginación |
| /pedidos/[codigo] | Detalle | Resumen, recorrido origen-destino, hitos, fechas, documentos y solicitar cambio |
| /documentos | Documentos | Filtros por código/categoría, descarga autorizada y temporal |
| /solicitudes | Solicitudes de cambio | Crear desde pedido, listar, estado y conversación autorizada |
| /empresa | Mi empresa | Datos básicos de su organización (solo lectura en MVP) |
| /empresas/[id] | Cuenta de empresa (Administrador interno) | Invitar, desactivar, reactivar la única cuenta activa |
| /operaciones | Dashboard operativo | Pedidos por estado, próximas recogidas/entregas, incidencias, solicitudes pendientes |
| /operaciones/pedidos | Cola operativa | Filtrar por empresa, código, estado, fechas; crear pedido |
| /operaciones/pedidos/nuevo | Crear pedido | Empresa, carga, remitente y destinatario, referencias, fechas y revisión |
| /operaciones/pedidos/[codigo] | Gestión de pedido | Estado mediante transición, comentarios, unidad y conductor, documentos y auditoría |
| /operaciones/solicitudes | Solicitudes | Revisar, pedir información, aprobar/rechazar y registrar motivo |
| /admin/empresas | Empresas | Crear/modificar/desactivar, ver usuarios |
| /admin/usuarios | Usuarios y roles | Invitar, suspender, asignar permisos internos definidos |
| /admin/auditoria | Auditoría | Búsqueda por fecha, actor, recurso, acción; solo lectura |
| web /seguimiento | Seguimiento público | Código y clave; estado, hitos públicas, fechas generales, soporte |

En detalle de pedido el encabezado muestra código, estado y última actualización; la línea de tiempo se ordena por fecha de evento y registra incidencias sin duplicar pasos. Vista privada muestra documentos y datos operativos según rol. Operaciones usa el mismo detalle con panel de acciones separado y confirmación de cambios sensibles. Cada pantalla debe tener estados vacío, cargando, error, permiso denegado y éxito.

## 7. Contratos de API v1
- Identity: POST /auth/login, POST /auth/logout, GET /auth/me, POST /auth/forgot-password, POST /auth/reset-password, POST /auth/accept-invitation. Sin registro público.
- Empresas: GET/POST /companies, GET/PATCH /companies/{id}; GET/POST /companies/{id}/members; cambios de rol / activación con autorización.
- Pedidos: GET /orders (paginado y filtrado por alcance), POST /orders, GET /orders/{code}; PATCH /orders/{code}/details (operaciones y reglas de fase), POST /orders/{code}/status-events; POST /orders/{code}/assignments; GET /orders/{code}/timeline.
- Tracking: POST /tracking/lookup con código y clave; GET /tracking/availability existente; POST /orders/{code}/tracking-credential/rotate solo Operaciones.
- Solicitudes: GET/POST /orders/{code}/change-requests; GET /change-requests; POST /change-requests/{id}/review; POST /change-requests/{id}/reply. Validar transiciones y alcance.
- Documentos: GET /orders/{code}/documents, POST /orders/{code}/documents (operador; subida vía API en MVP), POST /documents/{id}/download-link. Tipos permitidos PDF/JPEG/PNG, límites de tamaño configurables, validar contenido y cuarentena antes de mostrar; URL GET firmada por 2–5 minutos y no reutilizada como permiso permanente.
- Auditoría: GET /admin/audit (paginación y filtros). Respuestas ProblemDetails; 401/403/404, 409 concurrencia, 422 reglas de negocio según contrato. DTO públicos separados de modelos EF. Nunca serializar entidades, hashes ni secretos.

Los contratos de TypeScript compartidos se actualizarán en packages/contracts al implementar cada módulo. API versionada bajo /api/v1.

## 8. Orden de implementación y criterios de aceptación
1. Identity y persistencia: paquetes EF/Npgsql compatibles con .NET 10, DbContext/migración, roles internos, cookie segura, login/logout/me, autorización y pruebas; sin credenciales reales en git. Probar con PostgreSQL local o proyecto Free aislado. No habilitar registro público.
2. Empresas y membresía: CRUD, invitaciones, permisos por empresa, prueba con dos empresas y acceso cruzado rechazado.
3. Pedidos: alta operativa, código único, campos mínimos, lista/detalle cliente, estado inicial auditado, validaciones y concurrencia.
4. Tracking público: hash independiente del pedido, DTO mínimo, Turnstile y límites, prueba de datos sensibles ausentes.
5. Operaciones: transición válida, fechas reales, asignaciones, incidencias, solicitudes de cambio y dashboard operativo. Pruebas de rol y auditoría atómica.
6. Documentos: R2 privado, tipos/limites, descarga temporal autorizada, test de documentos ajenos y vencimiento.
7. Pilotaje: Resend en sandbox con consentimiento para envíos de prueba, Sentry con scrub, pruebas E2E, migraciones y backup/restore, staging separado y verificación de que no aparece ningún dato real en frontend público.

Gate de seguridad mínimo: login fallido no enumera usuarios; cliente A no puede listar, consultar, editar, solicitar ni descargar pedido de B; rol cliente/administrador sin Operations no cambia estado; dos cambios simultáneos no pierden auditoría; key inválida no muestra información; URL firmada vence; archivos privados no tienen URLs públicas; no se registra PII ni secretos en logs. El piloto no se publica mientras fallen estas pruebas.

## 9. Home, Quote y Tracking — alcance confirmado el 2026-12-10

### Navegación principal del cliente
- **Home** (/dashboard): métricas de su empresa, accesos a Get Quote y Spot Quote, y sus últimos pedidos.
- **Quote** (/quote): dos pestañas, Get Quote (/quote/get) y Spot Quote (/quote/spot), con historial en /quote/history.
- **Tracking** (/tracking): lista completa de pedidos de la empresa activa, búsqueda por código o referencia, filtro por estado y detalle /tracking/[codigo].
- Perfil y Mi empresa en menú secundario; Documentos y Solicitudes de cambio dentro del contexto del pedido o en el menú según rol.
- Mantener paleta institucional compartida: marino #000059, azul #329ad6, blanco #ffffff, neutrales #14213a/#5d6c80 y superficies claras. Títulos y texto funcional con familia legible; no usar fotografías en dashboards ni abusar de la tipografía display. Menú lateral de la aplicación, adaptación móvil y accesibilidad. Se conserva la pantalla de acceso.

### Home — métricas para decidir
| Indicador | Cálculo / alcance |
|---|---|
| Pedidos activos | Confirmados hasta en destino/reparto, incluidos los casos con incidencia activa |
| En tránsito | Pedidos en tránsito de la empresa, no conteo de movimientos |
| Entregados | Entregados en el intervalo seleccionado |
| Cotizaciones pendientes | Sin confirmación o revisión comercial, excluidas las vencidas/canceladas |
| Últimas actualizaciones | Últimos hitos de los pedidos propios, fecha y estado |
| Próximos recojos/entregas | Fechas programadas futuras de pedidos propios |
| Spot disponibles | Oportunidades publicadas y vigentes, sin información de clientes terceros |

Por defecto, métricas de actividad del mes y conteos de estado actual; mostrar el intervalo, moneda y significado de los indicadores. No inventar números: la API devuelve métricas reales y cero/estado vacío si no existe actividad. Operaciones tendrá panel separado y métricas de flota disponible/ocupada/mantenimiento, pedidos por estado y cotizaciones por resolver, según alcance autorizado.

### Quote / Get Quote
1. Cliente indica origen y destino (ubicación normalizada), fecha/franja de recojo, modalidad completa/consolidada, carga, bultos, peso, volumen, condiciones especiales y datos de contacto.
2. API obtiene unidades o tipos de unidad activos, compatibles con capacidad, requisitos, ruta, fecha y ventana de disponibilidad. Debe existir flota registrada previamente. Cada unidad real tiene placa, modelo/tipo, capacidades verificadas, estado de operación y calendario de bloqueos.
3. API determina los importes de los candidatos en base a tarifas comerciales registradas. La interfaz muestra unidad/tipo, capacidad, precio, moneda, vigencia, condiciones y si es precio referencial o confirmado. Nunca calcular precios en frontend ni inventarlos. Si no se ha configurado una tarifa o no existe unidad compatible, ofrecer revisión comercial, no mostrar precio falso.
4. Cliente selecciona una opción y solicita cotización. Guardar la oferta y sus importes como snapshot; si vence se debe volver a cotizar. No asignar ni vender una unidad por el mero hecho de mostrarla. Aceptación y confirmación operativa reservan capacidad en transacción, validan disponibilidad nuevamente y generan pedido con código TF; un pedido no se crea automáticamente por consultar precio.
5. Precio final, IGV, moneda, redondeo, descuentos y ajustes se calculan con reglas versionadas de Operaciones/Comercial. Propuesta v1: tarifas por ruta + tipo de unidad, componentes adicionales claros y vigencia; sin tarifa cargada significa pendiente de revisión. El equipo debe definir fórmula/lista de precios antes de activar la cotización automática.

### Quote / Spot Quote
Spot Quote es una **oportunidad de aprovechamiento de una unidad que queda disponible en un destino**, por ejemplo: unidad con viaje Lima → Huancayo; al finalizar en Huancayo puede aprovechar un segundo servicio Huancayo → Lima o Huancayo → otra localidad de Junín, evitando un desplazamiento vacío o mejorando la ocupación.
- Operaciones publica una oportunidad vinculada al viaje/unidad, localidad de disponibilidad, ventana de tiempo, corredor o destinos autorizados, capacidad restante, vigencia, condiciones y precio/descuento autorizado.
- El cliente indica origen, destino, fecha y carga; la API busca coincidencias de ubicación, ventana, capacidad y corredor. No revelar ruta de un cliente tercero, sus datos, conductor o placa.
- Inicialmente el descuento se consulta al equipo comercial: la oportunidad puede aparecer como "Solicitar tarifa Spot" sin porcentaje hasta que se apruebe. No aplicar un porcentaje predeterminado ni comunicar un ahorro ficticio.
- Estados oportunidad: borrador → publicada → reservada → utilizada; vencida/cancelada. Estados solicitud: pendiente → revisada → oferta enviada → aceptada/rechazada/vencida. Una reserva temporal expira y libera capacidad; si hay dos solicitudes concurrentes, la primera confirmada obtiene el cupo.
- Una oportunidad con oferta aprobada puede mostrar importe estándar, descuento y total Spot, todos calculados/validados por servidor. El valor estándar comparable debe venir de una tarifa válida, misma unidad/ruta/condiciones; no inventarlo. Descuento en moneda o porcentaje, nunca ambos sin regla aprobada.
- Si se cancela o retrasa el viaje base, revisar o retirar la oportunidad y notificar a operación; validar nuevamente antes de confirmar. Confirmar con el negocio si se permiten tramos parciales y consolidación en una misma unidad.

### Modelo de datos adicional
| Tabla | Campos esenciales |
|---|---|
| vehicle_types | id, model, max_weight_kg, max_volume_m3, max_packages opcional, service_types, is_active |
| vehicles (ampliar) | id, vehicle_type_id, plate, state (available/assigned/maintenance/inactive), verified_capacity_overrides, home_location_id, is_active |
| locations | id, country_code, region, province, district, normalized_name, unique_code |
| vehicle_availability | id, vehicle_id, starts_at, ends_at, kind (reservation/service/maintenance), quote_id/order_id nullable, status |
| routes | id, origin_location_id, destination_location_id, distance_km nullable, is_active |
| rate_cards | id, route_id, vehicle_type_id, service_type, currency, base_amount, tax_included, valid_from, valid_to, version, is_active, created_by |
| quotes | id, code unique, company_id, requested_by, kind (standard/spot), origin_id, destination_id, scheduled_at, cargo fields, status, expires_at, created_at, version |
| quote_offers | id, quote_id, vehicle_type_id, vehicle_id nullable, rate_card_id/version, base_amount, discount_amount, surcharge_amount, tax_amount, total_amount, currency, expires_at, approval_status, approved_by, approved_at |
| spot_opportunities | id, source_order_id, vehicle_id, available_location_id, starts_at, ends_at, allowed_destination/corridor, available_weight_kg, available_volume_m3, state, expires_at, published_by |
| spot_quote_matches | id, quote_id, opportunity_id, offer_id nullable, state, expires_at, approved_by |
| quote_events | id, quote_id, actor_user_id, event_type, comment, occurred_at; append-only |

Referencia en orders: accepted_quote_offer_id nullable (unique si conversión única). Registrar snapshot de la oferta aceptada y operador. Importes decimal/numeric, moneda ISO 4217, no float; no negativos; totales reproducibles, validar restricciones de descuentos y vigencia. Indexar quotes(company_id,created_at,state), rate_cards(route_id,vehicle_type_id,valid_from), spot_opportunities(available_location_id,state,starts_at,ends_at), reservations(vehicle_id,starts_at,ends_at). Evitar doble reserva mediante restricción/locking transaccional en PostgreSQL; para carga consolidada, validar capacidad residual bajo bloqueo. Informar flota por disponibilidad para un período, no solo un booleano estático.

### Tracking autenticado y público
- Portal: el usuario inicia sesión y ve únicamente los pedidos de la empresa a la que pertenece. No solicita otra contraseña por pedido. Muestra código, origen/destino, tipo, fecha, estado, historial, documentos y solicitudes según permisos.
- Web pública (/seguimiento): sin login, consulta un único código TF-000001 + clave específica del pedido. No reutilizar la contraseña del portal ni permitir enumeración por código. Solo estado, hitos públicos, fechas generales y soporte; sin documentos, datos sensibles ni lista de pedidos.
- La información proviene del mismo pedido y del mismo historial en API, con DTOs diferentes. No mantener estados duplicados.

### API adicional propuesta
- GET /api/v1/dashboard (métricas filtradas por empresa/rol)
- GET /api/v1/fleet/availability (operaciones); CRUD de tipos/unidades, bloqueos y tarifas solo roles autorizados
- POST /api/v1/quotes/estimate (candidatos estándar y tarifa referencial); POST /api/v1/quotes; GET /api/v1/quotes; GET /api/v1/quotes/{code}
- GET /api/v1/spot-opportunities (solo resumen publicable); POST /api/v1/quotes/spot (consulta/solicitud, no reserva)
- POST /api/v1/quotes/{code}/approve-offer; POST /api/v1/quotes/{code}/accept; POST /api/v1/quotes/{code}/confirm (crea reserva/pedido en una transacción, idempotente)
- POST /api/v1/operations/spot-opportunities y operaciones de publicación/vencimiento/retiro bajo autorización.

### Orden revisado (sin sacrificar seguridad)
1. Identity, empresa y permisos; 2. Flota registrada y capacidades/disponibilidad; 3. Rutas y tarifas estándar; 4. Get Quote, aprobación comercial y conversión en pedido; 5. Pedidos / Tracking privado y público; 6. Spot Quote sobre viajes y disponibilidad reales; 7. Operaciones, documentos, auditoría y métricas reales de Home; 8. Pruebas y piloto. Auditoría, autorización y validación se incorporan desde el primer módulo, no al final. Home puede tener diseño inicial con estados vacíos, no métricas inventadas.

## 10. Pendientes de validación del negocio
- Tarifas estándar por ruta/tipo de unidad, vigencia, moneda (PEN/USD), IGV, recargos y si el cliente ve precio referencial o propuesta firme.
- Quién mantiene tarifas y aprueba descuentos Spot, si se permite mostrar oportunidades sin descuento confirmado, plazo de oferta/reserva y reglas de cancelación.
- Qué define disponibilidad real: horario, ruta, ubicación después de entrega, capacidad restante y mantenimiento; confirmar datos de la flota.
- Confirmar métricas prioritarias y si operaciones visualiza toda la flota o solo su cartera.
- Confirmar si un usuario cliente puede pertenecer a más de una empresa y cómo selecciona empresa activa; diseño soporta varias membresías, UI MVP puede empezar con una.
- Alcance exacto de Operaciones (todas las empresas o cartera asignada) y quién crea empresas.
- Cancelación posterior al recojo, saltos de hitos y corrección de entrega.
- Qué hitos/fechas se muestran a clientes y consulta pública, qué documentos son privados/internos y cuándo pasan a disponibles.
- Política de caducidad/rotación de clave de seguimiento, retención de documentos y auditoría, tamaño máximo de archivo.
- Confirmar si FCL/LCL denominan operativamente carga completa/consolidada también para carga terrestre sin contenedor.
- Las cifras de costos compartidas son estimaciones de planificación, no contratación ni compra autorizada. Verificar tarifas y límites antes de piloto.

## Referencias técnicas
- [ASP.NET Core Identity (.NET 10)](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0)
- [Conexiones PostgreSQL en Supabase](https://supabase.com/docs/guides/database/connecting-to-postgres)
- [Seguridad de datos Supabase](https://supabase.com/docs/guides/database/overview)
- [Cloudflare R2: enlaces firmados](https://developers.cloudflare.com/r2/api/s3/presigned-urls/)

## Actualización operativa: PWA de conductor
El conductor es un cuarto rol interno limitado, sin permisos comerciales o acceso a datos de otras empresas. Operaciones prepara el pedido y asigna al conductor; este confirma recojo, salida, llegada y entrega desde una PWA instalable y autenticada con su cuenta individual, sin dependencia del dispositivo. La API deriva el siguiente estado, verifica versión, asignación y disponibilidad; historial y reservas son transaccionales. La PWA no persiste datos privados ni marca cambios offline. Se requiere conexión e interacción con el vehículo detenido. La consulta pública y la infraestructura de producción siguen deshabilitadas.