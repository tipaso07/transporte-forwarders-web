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

## Se puede avanzar ahora en local

- [ ] Repetir el recorrido completo con dos empresas ficticias, un usuario de Operaciones y un conductor. Cotizar, aprobar, aceptar, convertir, asignar, completar los tres hitos, compartir un documento y verificar el seguimiento público y privado.
- [ ] Ensayar la solicitud de acceso con una empresa ficticia, verificar el contacto, aprobar o rechazar y emitir la invitación manualmente. Confirmar quién será el encargado del piloto y el tratamiento de solicitudes rechazadas.
- [x] Matriz local verificada con cuentas ficticias de Cliente, Operaciones, Administración y Conductor. Se comprobaron rutas directas, menús y permisos en la API.
- [ ] Repetir la matriz de acceso al desplegar el piloto. Cliente y Conductor sin acceso a la intranet, personal interno sin acceso a la extranet y Administración sin acciones exclusivas de Operaciones.
- [ ] Repetir pruebas de permisos. Comprobar que una empresa no pueda ver ni descargar los datos de otra y que un conductor solo pueda avanzar su viaje. Revisar qué datos salen en la consulta pública y en los registros técnicos.
- [ ] Probar casos de error y concurrencia. Tarifa ausente, oferta vencida, unidad ocupada, doble reserva Spot, conductor reasignado, corrección de hito y caída de red en mitad de una acción.
- [ ] Repetir pruebas de acceso y recuperación. Enlace vencido o ya usado, revocación de sesiones, código de respaldo de un solo uso y recuperación sin desactivar el autenticador. Usar el buzón y simulador locales.
- [ ] Preparar, con datos ficticios, los formatos de flota, tarifas, empresas y conductores que se pedirán al equipo. Definir responsables para validar y cargar cada lista.
- [ ] Preparar un procedimiento de alta y reemplazo de MFA, baja de accesos, actualización y reversión de la API. Ensayar respaldo y restauración de PostgreSQL en una base separada.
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
