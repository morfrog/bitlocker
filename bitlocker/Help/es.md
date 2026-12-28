# BitLocker Manager

Una pequeña aplicación de Windows que muestra tus unidades de BitLocker y desbloquea o bloquea varias a la vez.

## Qué hace

- Muestra el tamaño y el estado de cada unidad, si Windows la desbloquea automáticamente y si tiene contraseña. Haz clic en una columna para ordenar por ella o usa su botón de filtro.
- Desbloquea todas las unidades bloqueadas que selecciones, con una contraseña o una clave de recuperación de 48 dígitos. **Ctrl+L** selecciona todas las unidades bloqueadas.
- Bloquea unidades. Nunca fuerza el cierre de una unidad mientras haya archivos abiertos.
- Desactiva el desbloqueo automático, para que una unidad permanezca bloqueada después de reiniciar hasta que la desbloquees. También funciona en Windows Home.
- Establece una contraseña en una unidad que no tiene. En Windows Home, la contraseña solo funciona en esta aplicación. Consulta [cómo crear una unidad protegida con contraseña en Windows Home](#crear-una-unidad-protegida-con-contraseña-en-windows-home).
- Funciona en inglés, alemán, francés, español, italiano, portugués de Brasil, japonés y chino simplificado. Usa el mismo idioma que Windows, a menos que elijas otro en **Configuración**.

> **Guarda primero tus claves de recuperación.** Sin una contraseña o una clave de recuperación, una unidad bloqueada no se puede volver a abrir. Windows suele guardar las claves de recuperación en tu [cuenta Microsoft](https://account.microsoft.com/devices/recoverykey).

## Instalación

Descarga `BitLockerManager.msi` de la [última versión](https://github.com/morfrog/bitlocker/releases/latest) y ejecútalo. Te preguntará cómo debe ejecutarse la aplicación:

- **Servicio y aplicación** (Service and app) (recomendado): un servicio en segundo plano hace el trabajo. La aplicación no necesita permisos de administrador.
- **Aplicación independiente** (Standalone app): no hay servicio y la aplicación pide permisos de administrador cada vez que la abres.

Para cambiar más adelante, desinstálala y vuelve a ejecutar el instalador. En Windows Home, después tendrás que volver a establecer las contraseñas de tus unidades, así que conserva sus claves de recuperación.

La última página puede abrir la aplicación por ti.

Al desinstalar la aplicación se desactiva **Ejecutar al inicio**. Se conservan las contraseñas que solo funcionan en esta aplicación, por si la vuelves a instalar. Para eliminarlas también, quita antes cada una como se describe en [Contraseñas en Windows Home](#contraseñas-en-windows-home), o elimina la carpeta que se indica ahí. Las unidades con el desbloqueo automático desactivado siguen así, y entonces necesitan su clave de recuperación.

También puedes ejecutar la aplicación sin instalarla. Te ofrecerá instalar el servicio o ejecutarse de forma independiente.

## Crear una unidad protegida con contraseña en Windows Home

Windows Home no tiene ninguna opción para activar BitLocker en una unidad que elijas. Pero si su función Cifrado de dispositivo está activada, Windows puede cifrar por sí mismo una partición nueva de tu unidad interna. Después, esta aplicación puede bloquear esa partición y abrirla con una contraseña.

**Cómo funciona en Windows Home:** Home no tiene ninguna opción para desactivar el desbloqueo automático. En su lugar, la aplicación elimina la clave que Windows guardó para abrir la unidad por sí mismo. Microsoft no documenta este método, así que una actualización de Windows podría hacer que deje de funcionar, y es posible que no puedas volver a activar el desbloqueo automático. Windows lo vuelve a activar unos segundos después de desbloquear una unidad así, por lo que la aplicación lo desactiva de nuevo. Si desbloqueas la unidad en el Explorador de archivos, elige otra vez **Desactivar desbloqueo automático**.

**1. Comprueba que Cifrado de dispositivo esté activado.** Abre **Configuración > Privacidad y seguridad > Cifrado de dispositivo**. Si no aparece, o bien no has iniciado sesión como administrador o bien este equipo no lo admite. Sin esa función, estos pasos no funcionarán. Al activarla también se cifra tu unidad de Windows, así que asegúrate de poder encontrar también la clave de recuperación de esa unidad.

**2. Crea la partición.** Haz antes una copia de seguridad de todo lo importante, porque esto modifica tu unidad principal.

1. Haz clic con el botón derecho en el botón Inicio y elige **Administración de discos**.
2. Haz clic con el botón derecho en tu partición **C:**, elige **Reducir volumen** y escribe el tamaño que quieres que tenga la unidad nueva, en MB (10240 son 10 GB).
3. Haz clic con el botón derecho en el nuevo espacio **No asignado**, elige **Nuevo volumen simple** y sigue los pasos. Usa NTFS y asígnale una letra de unidad.

**3. Espera a que Windows la cifre.** Abre esta aplicación y presiona **Actualizar** hasta que el estado de la unidad nueva sea **Desbloqueada**. **Cifrando** significa que no ha terminado. Si se queda en **Sin cifrar**, reinicia Windows y vuelve a mirar. No pongas nada privado en ella hasta que esté cifrada.

**4. Guarda su clave de recuperación.** Cada unidad tiene la suya. Búscala en tu [cuenta Microsoft](https://account.microsoft.com/devices/recoverykey) y guarda una copia en algún lugar que no sea este equipo. Para ver su id. de clave, selecciona la unidad en esta aplicación y pasa el puntero por **Contraseña o clave de recuperación**.

**5. Establece una contraseña.** Selecciona la unidad, presiona la flecha situada junto a **Bloquear** y elige **Establecer contraseña**. Si instalaste el servicio, escribe también la clave de recuperación de la unidad, para demostrar que es tuya. Después, pruébala: presiona **Bloquear** y desbloquea la unidad con la contraseña.

**6. Desactiva el desbloqueo automático.** Selecciona la unidad, elige **Desactivar desbloqueo automático** en el mismo menú y sigue los pasos. La columna Autodesbloqueo debería quedar vacía. Si Windows todavía está cifrando la unidad, espera a que termine.

**7. Reinicia y comprueba que la unidad esté bloqueada.** Después, abre esta aplicación para desbloquearla.

Una vez desbloqueada, la unidad está abierta para cualquiera que use el equipo, y para cualquier programa, hasta que la bloquees. No instales programas en ella ni guardes ahí archivos que Windows necesite al iniciarse.

La contraseña solo funciona en esta aplicación. Consulta [Contraseñas en Windows Home](#contraseñas-en-windows-home) para saber qué significa eso y cómo se protege.

## Cómo se tratan las contraseñas

La última contraseña que funcionó se conserva en la memoria, cifrada, hasta que se cierra la aplicación, para poder desbloquear la siguiente unidad. Nunca se guarda en el disco.

Mientras no la estás editando, el cuadro de contraseña contiene una falsa de la misma longitud, para que el software que lea el cuadro no pueda ver la real. La contraseña real vuelve cuando pones el foco en el cuadro, lo editas o presionas el botón del ojo, y se sustituye de nuevo tras cinco segundos sin escribir.

Esto no protege contra el software que se ejecuta como administrador, ni mientras estás escribiendo. Cualquiera que esté ante el teclado puede presionar el botón del ojo.

### Contraseñas en Windows Home

Windows Home no puede agregar contraseñas a las unidades. En su lugar, la aplicación obtiene de Windows la clave de recuperación de la unidad, la cifra con tu contraseña y el chip de seguridad (TPM) de este equipo, y la guarda en este equipo. Cuando escribes la contraseña, la aplicación descifra la clave de recuperación y desbloquea la unidad con ella.

- Solo funciona en esta aplicación y en este equipo. Con una aplicación independiente, además solo funciona desde la misma cuenta de Windows. El Explorador de archivos y otros equipos siguen pidiendo la clave de recuperación.
- **Guarda la clave de recuperación también en otro lugar.** Si olvidas la contraseña, reinstalas Windows o se restablece el TPM, es la única forma de acceder.
- Los archivos están en `C:\ProgramData\BitLockerManager`, que solo los administradores pueden abrir. El nombre de cada archivo es el id. de la clave de recuperación.
- Para quitar una contraseña, elige **Establecer contraseña** y escribe la clave de recuperación de la unidad como contraseña nueva. La aplicación te ofrecerá entonces eliminar la que guardó.
- Una copia de un archivo no sirve de nada en otro equipo, ni siquiera con la contraseña correcta.
- El software que se ejecuta como administrador en este equipo aún podría intentar adivinar la contraseña, así que usa una larga. Cada intento necesita 512 MB de memoria y tarda alrededor de un segundo.
- Cambiar la contraseña no afecta a las copias antiguas del archivo. En este equipo, esas copias se siguen abriendo con la contraseña anterior hasta que se reemplace la clave de recuperación de la unidad.

La clave se cifra con AES-256 y se autentica con HMAC-SHA256. Ambas claves necesitan la contraseña, reforzada con scrypt (N = 2^19, r = 8, p = 1) y una sal aleatoria, y un secreto aleatorio cifrado con una clave RSA que nunca sale del TPM. Si no se puede usar el TPM, no se guarda nada.

## Cómo se protege el servicio

La aplicación se comunica con el servicio mediante una canalización con nombre, que solo funciona en este equipo.

- Antes de enviar nada, la aplicación comprueba con Windows que la canalización pertenezca al servicio instalado.
- El servicio comprueba qué programa lo llama. Debe ser la aplicación de la carpeta de instalación, que solo los administradores pueden modificar. Si el servicio está firmado, la aplicación debe tener la misma firma.
- La aplicación también debe responder a un desafío aleatorio, con un secreto que el servicio crea cada vez que se inicia.
- Cualquiera que haya iniciado sesión en este equipo puede usar la aplicación para ver las unidades, bloquearlas, desbloquearlas con la contraseña o clave correcta y desactivar el desbloqueo automático.
- Para establecer una contraseña, se necesita la clave de recuperación de la unidad o su contraseña actual. El propio servicio lo comprueba. Después de una incorrecta, espera un segundo antes de probar otra.
- Las versiones firmadas se niegan a cargar bibliotecas que no tengan la misma firma.

Esto no detiene al software que se ejecuta como administrador. El software que se ejecuta con tu cuenta aún podría manipular la aplicación mientras está abierta o ver lo que escribes.

