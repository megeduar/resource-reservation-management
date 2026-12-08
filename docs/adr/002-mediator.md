# ADR 002: Un handler por caso de uso

La prueba pide separar los casos de uso y compartir la validación y el registro
de actividad. Elegimos MediatR 12.4.1 (Apache-2.0) para resolverlo sin mantener
un mediador propio.

Cada comando o consulta tiene su handler. El pipeline valida la petición antes
de ejecutarla y registra su duración y correlación, sin volcar datos del cliente.
Las consultas leen solo los datos que necesitan, sin seguimiento de cambios de EF.

Para las escrituras usamos la Unit of Work, que guarda la reserva y la Outbox
juntas. Añadir otra capa de transacciones al pipeline duplicaría esa responsabilidad.
MediatR también despacha los eventos de dominio, pero esa adaptación queda fuera
del dominio para que este no dependa de la librería.

El coste es una dependencia más en Application, con su versión fijada. Para el
tamaño de este proyecto, resulta más sencillo que implementar y probar nuestro
propio sistema de handlers y pipeline.
