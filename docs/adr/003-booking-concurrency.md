# ADR 003: Solapes y concurrencia

Comprobar si una reserva se solapa antes de confirmarla ayuda, pero dos peticiones
pueden hacer esa consulta a la vez y encontrar el hueco libre.

La última palabra la tiene PostgreSQL. Una restricción de exclusión GiST impide
guardar dos reservas confirmadas del mismo recurso con horarios solapados.
Usamos intervalos `[inicio, fin)`: una reserva puede empezar justo cuando termina
otra. Las reservas pendientes pueden solaparse.

La comprobación previa sigue en la Specification. Si otra petición se adelanta,
la base de datos rechaza la escritura y la API devuelve `booking.overlap`.
Para dos cambios sobre la misma reserva usamos `xmin`, que permite detectar el
conflicto y devolver `booking.concurrent_update`.

Aceptamos depender de esta capacidad de PostgreSQL. Un bloqueo en memoria no
protegería varias instancias y gestionar bloqueos por recurso añadiría complejidad.
Si la operación falla, también se descartan sus mensajes Outbox: no se anuncia
un cambio que no llegó a guardarse.
