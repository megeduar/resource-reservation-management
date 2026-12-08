# ADR 005: Tabla genérica y composición en React

La prueba pide una tabla reutilizable. Separamos su presentación de la lógica
de reservas, las peticiones HTTP, los filtros y la navegación.

`GenericTable<T>` recibe los datos y las funciones para dibujar sus filas.
Se ocupa de la estructura de la tabla y de los estados de carga y vacío.
`BookingsTable` define las columnas, fechas y estados de las reservas; la página
resuelve la navegación y la paginación. Los filtros quedan en la URL y TanStack
Query gestiona los datos remotos.

La tabla mantiene el HTML semántico y un nombre accesible. Las filas con acción
se pueden recorrer con Tab y activar con Enter. Pulsar un enlace o un botón
dentro de una fila conserva su propia acción, sin activar también la fila.

Preferimos esta composición a añadir una librería de tablas para las pocas
funciones que necesitamos. A cambio, cada consumidor define sus columnas.
Los tests cubren tanto los estados visuales como la interacción con ratón y teclado.
