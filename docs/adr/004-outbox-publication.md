# ADR 004: Guardar el cambio antes de anunciarlo

Guardar la reserva y publicar directamente en RabbitMQ deja un hueco: la primera
operación puede funcionar y la segunda fallar. Por eso guardamos la reserva y
su evento en la Outbox dentro de la misma transacción.

Tras el commit, despertamos al publicador para que envíe el evento cuanto antes.
También hay un sondeo de recuperación si se pierde ese aviso o se reinicia la API.
El mensaje se marca como procesado cuando RabbitMQ confirma su recepción.
Si el broker está caído, la reserva queda guardada y la publicación se reintenta.

Notifications y Realtime reciben copias del evento en colas distintas. El Worker
guarda la notificación y evita duplicados por `EventId` antes de confirmar la
entrega. Realtime avisa por SignalR y el frontend vuelve a consultar la API;
no necesita esperar a que Notifications termine.

La entrega puede repetirse, así que los consumidores deben tolerar duplicados.
Los mensajes que el Worker no puede procesar acaban en una cola de errores.
Aceptamos esta gestión de reintentos a cambio de poder recuperarnos de una caída
sin perder el cambio ni anunciar una reserva que no se guardó.
