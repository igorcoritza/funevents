# Idempotencia de los consumidores de Service Bus

**Principio:** todo servicio que lee de una cola debe ser idempotente. Procesar un mensaje N veces
debe dejar el sistema igual que procesarlo una vez.

## Por qué es imprescindible

La entrega es *al menos una vez*, nunca *exactamente una*. Un mensaje puede llegar repetido porque:

- el relay del outbox publica en Service Bus y se cae antes de marcar la fila como enviada: la republica;
- el consumidor procesa y guarda, pero se cae antes de hacer `Complete`: Service Bus lo reentrega;
- caduca el bloqueo del mensaje mientras se procesa y otra instancia lo recibe;
- alguien reprocesa a mano la dead-letter queue.

Y los duplicados pueden llegar **a la vez** a dos instancias del mismo servicio.

## Dos capas de defensa (las dos son necesarias)

| Capa | Dónde | Qué evita | Clave |
|---|---|---|---|
| 1. Inbox | `MessageConsumer` (librería `FunEvents.Messaging`) | Reproceso del *mismo mensaje* | `MessageId` (PK de la tabla `Inbox`) |
| 2. Clave de negocio | Cada handler | Reproceso del *mismo hecho* en mensajes distintos | Clave natural o estado, p. ej. `ReservationId` |

La capa 1 es genérica y la ejecuta el consumidor por todos los handlers. La capa 2 es responsabilidad
de cada handler y está declarada en el contrato `IMessageHandler`.

## Cómo funciona el consumidor

Para cada mensaje, **en una única transacción** (un solo `SaveChanges`):

1. ¿Está el `MessageId` en el Inbox? Sí → se completa sin ejecutar nada.
2. Se ejecuta el handler (cambios de dominio + mensajes nuevos al outbox).
3. Se inserta el `MessageId` en el Inbox.
4. Solo tras guardar se hace `Complete` en Service Bus.

Si dos instancias procesan el mismo mensaje a la vez, la PK del Inbox hace fallar a una; esa lo detecta
(el mensaje ya está en el Inbox) y lo completa como duplicado. Si dos instancias se pisan sobre la misma
fila de negocio (`RowVersion`), se repite el handler con datos frescos hasta 5 veces.

Como cambios, respuesta (outbox) y marca (inbox) van juntos, no hay estado intermedio: o el mensaje
quedó procesado del todo o no quedó procesado.

## Handlers actuales

| Servicio | Mensaje | Clave de idempotencia |
|---|---|---|
| Inventory | `ReservationRequested` | `StockHold.ReservationId` (si existe, no se descuenta ni se responde otra vez) |
| Reservations | `StockReserved` / `StockRejected` | Solo se transiciona desde `Pending` (un estado final no se vuelve a cambiar) |

Cada handler nuevo debe declarar aquí su clave.

## Qué se ha comprobado

- El mismo mensaje reenviado (mismo `MessageId`): procesado una vez (Inbox).
- La misma reserva en dos mensajes con distinto `MessageId`: se descuenta una vez (`StockHold`).
- Dos instancias de Inventory compitiendo con 380 mensajes: cada aforo se concede exactamente, sin pérdidas.
- Pendiente (paso 8): tests automáticos de todo lo anterior.
