# ADR 001: Validación cerca del usuario y del negocio

Queremos que el formulario avise pronto de un error, pero las reglas deben
cumplirse también si alguien llama a la API directamente.

Por eso validamos en varios puntos. React Hook Form y Zod ayudan al usuario
mientras rellena los datos. En el servidor, FluentValidation comprueba las
peticiones antes de ejecutar el caso de uso. El dominio protege sus propias
reglas, como las fechas y los cambios de estado de una reserva.

La API devuelve errores con un código y, cuando corresponde, el campo afectado.
Así el formulario puede mostrar el mensaje junto al dato que hay que corregir.
Las fechas se envían en UTC y se muestran en la hora local del usuario.

Repetimos algunas comprobaciones a propósito: el cliente da una respuesta rápida
y el servidor decide si la operación es válida. Para los solapes, PostgreSQL
aporta la garantía final cuando llegan peticiones simultáneas.
