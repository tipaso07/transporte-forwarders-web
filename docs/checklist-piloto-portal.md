# Checklist del piloto del portal

Última actualización 13/12/2026.

Marcar una tarea cuando se haya comprobado en el entorno que diga el punto. Registrar la fecha y el resultado si cambia un bloqueo o se completa una prueba. Los datos de trabajo, credenciales y casos reales se manejan por los canales autorizados del equipo.

## Disponible en el código

- [x] Extranet de clientes en `/clientes` e intranet de Operaciones y Administración en `/intranet`, con una API y base de datos compartidas. La PWA de conductores conserva su propio acceso.
- [x] Inicio con métricas según el rol y seguimiento privado con historial de pedidos.
- [x] Acceso para Cliente, Operaciones, Administrador y Conductor. Una cuenta activa de cliente por empresa, con invitación y baja auditada.
- [x] Registro de flota, disponibilidad y baja de unidades. Cotización estándar, aprobación comercial, aceptación y conversión a pedido. La cotización Spot permite que Operaciones publique alternativas y cotice el importe manualmente.
- [x] Operaciones puede preparar viajes, asignar una unidad y un conductor, gestionar solicitudes de cambio y resolver incidencias. El conductor ve su viaje asignado y marca Recogido → En camino → Entregado.
- [x] Seguimiento público con código TF y clave por pedido. La vista pública muestra estado, hitos, fechas generales y soporte.
- [x] Flujo de carga, revisión y descarga de documentos privados. La integración de almacenamiento y antivirus requiere validación en el entorno de ensayo.
- [x] Microsoft Authenticator y códigos de respaldo para Administración y Operaciones. Un alta con Microsoft Authenticator se validó desde el celular.
- [x] Recuperación de contraseña probada con el buzón local. Integración de Resend validada con un simulador.
- [x] Formulario de solicitud de acceso para clientes y revisión manual desde Administración → Empresas. Una aprobación permite gestionar la invitación existente.
- [x] Resend verificó `auth.transfwd.pe`. La clave de envío ya fue creada.

## Validación local del 13/12/2026

Se probó la revisión `ad9a51e` con cuentas ficticias, PostgreSQL local, almacenamiento de documentos local y Resend en modo simulado. La web local de seguimiento se probó por separado de la extranet.

| Rol o flujo | Casos comprobados |
| --- | --- |
| Cliente | Los totales del cotizador móvil funcionan sin `crypto.randomUUID`. Los servicios adicionales pasan a revisión. El cliente acepta sus propias ofertas y consulta sus pedidos. Otra empresa no puede aceptar la oferta, modificar el pedido, listar documentos ni obtener enlaces de descarga. |
| Operaciones | Aprobación comercial y conversión reservan una sola unidad. En Spot se respeta la unidad del viaje base, la entrega previa y la conversión simultánea de alternativas. Verificadas reprogramación, cancelación previa al recojo, corrección de hitos e incidencias. |
| Administración | Alta por solicitud, rechazo, invitación de un solo uso y rechazo de una segunda cuenta activa para la empresa. Verificados el historial de licencias y la vista de alertas. Operaciones no puede revisar solicitudes de acceso. |
| Conductor | Viaje asignado visible por defecto, tres hitos hasta entrega, rechazo de otro conductor, solapamientos bloqueados y reasignación tras revocar el acceso. El manifiesto, el service worker y los iconos respondieron en el portal local. La instalación en teléfonos con HTTPS queda para ensayo. |
| Seguimiento y documentos | Consulta pública desde la web local, rechazo de clave incorrecta, rotación y revocación. Carga PDF, revisión, descarga por la empresa autorizada, archivo y rechazo de extensión falsa. El modo local se probó sin R2 ni antivirus. |
| Recuperación | Respuesta idéntica para correos conocidos y desconocidos, un solo uso del enlace aun con dos envíos simultáneos, revocación de sesiones y conservación del autenticador y sus respaldos. Resend simulado procesó una sola entrega y limpió el contenido de la cola. |
| Vencimientos | Registro de SOAT, revisión y licencia, avisos exigibles por fecha, historial, rechazo de una actualización con versión anterior y ajuste del aviso al renovar. Cliente y conductor fuera del registro interno. |

**Hallazgo corregido en local.** Seguimiento → Solicitudes de cambio usa el generador de identificadores del cotizador. Se probó en Chrome con vista móvil de 390 px y una conexión HTTP sin `crypto.randomUUID`. Se perdió a propósito la primera respuesta después del guardado. Al reintentar con los mismos datos, la API devolvió la misma solicitud y se comprobó un solo registro con un solo evento en el historial. Dos reintentos simultáneos devolvieron el mismo registro. La API rechazó una segunda solicitud abierta para el mismo dato, una clave reutilizada con otro valor, un motivo vacío y el envío por otra empresa o por Operaciones.

## Se puede avanzar ahora en local

- [x] Corregir «Solicitar cambio» y verificar por HTTP local que un reintento reutiliza el identificador y conserva una sola solicitud.
- [x] Ofertas vencidas, con fechas controladas en PostgreSQL local. El cliente no pudo aceptar una oferta vencida y Operaciones no pudo convertir una que venció después de ser aceptada. No se creó un pedido y la solicitud vencida volvió a revisión al editarla.
- [x] Enlace de recuperación vencido, con la fecha de caducidad ajustada en la base de pruebas. Se rechazó el enlace sin cambiar la contraseña ni invalidar la sesión. Se solicitó otro mediante el buzón simulado y el enlace anterior siguió inválido.
- [x] Reintento del conductor, en Chrome con vista móvil. Sin conexión se bloquearon los cambios. Al reconectar se recuperó el viaje. Tras perder la respuesta después del guardado, «Volver a consultar» mostró el hito ya guardado. La versión anterior se rechazó y el historial quedó con un solo evento por hito.
- [x] Recorrido de punta a punta con el pedido ficticio TF-000042. La cotización estimada pasó por aprobación de Operaciones, aceptación del cliente y conversión al mismo pedido. El conductor registró recojo, tránsito y entrega. El cliente vio los hitos en la extranet y la web pública los mostró con código y clave. Operaciones cargó y liberó un cargo en PDF para el cliente. Se comprobó que la descarga coincide con el archivo original y que otra empresa o una sesión anónima no puede usar el enlace en el entorno local.
- [x] Preparar el Excel `plantillas-datos-piloto.xlsx`, con hojas para flota, vencimientos de SOAT y revisión técnica, tarifas, empresas y conductores con sus licencias. La guía propone responsables por área y explica cómo revisar registros duplicados, incompletos o con fechas inválidas.
- [ ] Prioridad 1. Confirmar quién revisará cada hoja, solicitar los datos al equipo y validarlos antes de cargarlos en el portal.
- [x] Documentar el [alta y reemplazo de MFA y la baja de accesos](procedimiento-mfa-bajas-respaldo.md), con pasos de verificación para clientes y conductores.
- [x] Ensayar respaldo y restauración de PostgreSQL 18 en una base local separada el 13/12/2026. Coincidieron los datos de 30 tablas y 16 migraciones. La API arrancó sobre la copia, aceptó un código de respaldo una sola vez y rechazó la sesión anterior de un cliente dado de baja y su nuevo inicio de sesión.
- [x] Implementar y probar en local la baja auditada de Administración y Operaciones en **Intranet → Cuentas internas**. Se rechazaron dos sesiones abiertas de Operaciones, una de Administración, un desafío de MFA pendiente y los nuevos ingresos. El reintento no duplicó la auditoría. Una baja simultánea entre administradores dejó a uno con acceso.
- [ ] Habilitar el alta y reemplazo de MFA para cuentas reales y ensayar su baja auditada en el entorno aprobado antes del piloto.
- [ ] Preparar y ensayar el procedimiento de actualización y reversión de la API.
- [ ] Revisar rendimiento con datos ficticios representativos. Medir tiempos del listado de pedidos, métricas y cotizaciones para tener una referencia antes del despliegue.

## Por confirmar con Infraestructura

- [ ] Confirmar si el equipo autoriza un servidor Docker propio para esta API o si se usará otro servicio. Acordar quién administra despliegues, accesos, respaldos y alertas.
- [ ] Definir la URL HTTPS de ensayo para la API y cómo se conectarán el portal y la web pública desde Vercel. Acordar si la PWA estará en el portal o en un subdominio propio.
- [ ] Acordar la separación de ensayo y producción para la API, PostgreSQL, documentos y claves. Mantener Ubuntu fuera del alcance hasta que se confirme su uso.
- [ ] Con la API de ensayo confirmada, configurar conexión TLS a PostgreSQL, usuarios separados para ejecución y migraciones, permisos mínimos y acceso exclusivo desde la API. Aplicar migraciones en ensayo y comprobar que una copia se puede restaurar.
- [ ] Antes de publicar el formulario de acceso, confirmar el texto de privacidad y activar `Portal__EnableCustomerAccessRequests` en la API y `PORTAL_ENABLE_CUSTOMER_ACCESS_REQUESTS` en el portal, con Turnstile configurado.
- [ ] Validar HTTPS, proxy de confianza, orígenes, cookies, Turnstile y límites de solicitudes para acceso, seguimiento y recuperación. Verificar que el monitoreo omita datos personales y secretos.
- [ ] Configurar R2 privado y ClamAV en la red de la API. Verificar cargas, permisos entre empresas, vencimiento de enlaces y bloqueo de cargas cuando el antivirus no esté disponible.
- [ ] Guardar la clave de Resend en un gestor de contraseñas hasta confirmar la API. Transferirla después al secreto `PasswordRecovery__ResendApiKey` del backend y configurar `PasswordRecovery__ResendFrom` como remitente con `no-responder@auth.transfwd.pe`. Mantener desactivado el envío real hasta autorizar la prueba.

## Datos y decisiones que debe entregar el equipo

- [ ] **Flota.** Lista de unidades activas y dadas de baja, con placa, marca, modelo, tipo de unidad, capacidad de carga, volumen y disponibilidad inicial. Confirmar quién registra mantenimiento, bloqueos y cambios de disponibilidad.
- [ ] **Tarifas estándar.** Matriz por origen, destino y tipo de unidad. Definir moneda, IGV, recargos, vigencia y cuándo se muestra una estimación o se deriva a revisión comercial.
- [ ] **Cotización Spot.** Definir rutas y ventanas admitidas, descuento o rango permitido, quién lo aprueba, cuánto dura la oferta y qué pasa si cambia el viaje base. El equipo debe validar el precio antes de aplicar descuentos automáticos.
- [ ] **Empresas y accesos.** Elegir empresas del piloto y un contacto autorizado por empresa. Confirmar quién tendrá acceso de Operaciones o Administración y quién hará las altas y bajas.
- [ ] **Conductores.** Validar quiénes participarán, qué datos se necesitan para el alta, cómo recibirán su invitación y cómo se reasigna un viaje ante una ausencia.
- [ ] **Operación y visibilidad.** Confirmar cancelaciones después del recojo, correcciones tras la entrega, documentos visibles al cliente, plazos de conservación y contacto de soporte. Confirmar si Operaciones ve todos los clientes o una cartera asignada.

## Vencimientos y papeletas de flota

- [x] Registro local de SOAT y revisión técnica por unidad, y de licencias por conductor. Guarda número, vencimiento, categoría cuando corresponde e historial de renovaciones. Operaciones registra documentos de flota y licencias. Administración consulta los documentos de flota y puede registrar licencias.
- [x] Vista interna con filtros para vigentes, por vencer, vencidos y sin registro. Cada renovación conserva la versión anterior y su autor se registra en auditoría.
- [x] Alertas internas al entrar a la intranet. Se agrupan por vencidos y por tramos de 0 a 7, 8 a 15 y 16 a 30 días, con fecha local de Lima. El aviso refleja la última vigencia registrada.
- [ ] Validar con el encargado los plazos de aviso y quién recibirá futuras notificaciones por correo, si se autoriza ese canal. Confirmar qué comprobantes se guardarán y su política de acceso.
- [ ] Confirmar si una vigencia vencida bloquea una asignación o genera una advertencia. Revisar el caso de documentos con datos incompletos.
- [ ] Validar el costo por consulta y la cobertura de [PlacApi para papeletas en Perú](https://placapi.com/docs/multas-peru) con el encargado. El servicio publicado consulta SUTRAN, SAT de Lima y Callao. Acordar cómo se revisarán otras jurisdicciones.
- [ ] Diseñar una consulta por placa activa al cierre de cada mes, en hora de Lima. Registrar la fecha y la cobertura por fuente, y tratar una consulta parcial o fallida por separado de un resultado sin papeletas. Controlar reintentos y duplicados para evitar cobros repetidos.
- [ ] Probar el proceso con respuestas simuladas y placas ficticias. Programar consultas reales solo después de autorizar proveedor, presupuesto y entorno. Mantener la clave del proveedor en la API.

## Antes de abrir el piloto

- [ ] Cargar flota, tarifas, cuentas y viajes aprobados para el piloto. Validar una cotización y un pedido con Operaciones antes de invitar a los clientes.
- [ ] Probar la instalación y el recorrido del conductor con HTTPS en iPhone y Android. Revisar reasignaciones, incidencias y reintentos tras perder conexión.
- [ ] Acordar un destinatario de ensayo y, solo con autorización explícita, enviar un correo real de recuperación. Confirmar recepción, remitente, vencimiento y uso único del enlace.
- [ ] Repetir las pruebas de privacidad en ensayo, revisar auditoría, comprobar alertas de disponibilidad y registrar quién da el visto bueno para abrir el piloto.

[Arquitectura de la etapa 1](architecture/portal-stage-1.md) · [Guía de la API y pruebas locales](../apps/api/README.md)
