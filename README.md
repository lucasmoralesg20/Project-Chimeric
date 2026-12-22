# Project Chimeric

Chimeric es un juego de acción en tercera persona para Windows, desarrollado en Unity como trabajo final de máster. El jugador controla una quimera en **Soteria Waterfront**, una isla urbana. Romper elementos del entorno y derrotar enemigos alimenta la progresión durante la partida: al alcanzar un umbral, la quimera crece y el jugador elige una mejora que puede cambiar tanto sus parámetros como sus posibilidades de movimiento.

Esta guía está pensada para quien evalúa el proyecto. Para entenderlo no hace falta leer todos los scripts de principio a fin: conviene empezar por una partida y seguir después los recorridos descritos aquí. Los nombres en código sirven para localizar cada responsabilidad en Unity.

### Cómo usar esta guía

- **Si recibiste el ejecutable de entrega**, consulta [el recorrido del candidato de Windows](#9-recorrido-del-candidato-de-windows). Inicia desde el paquete extraído, no desde el ZIP de GitHub.
- **Si estás revisando el código de GitHub**, los apartados 1–8 explican lo que contiene esta copia pública. Abre Waterfront directamente para seguir los ejemplos. Los ajustes de escena, controles y comportamientos que se indiquen en esos apartados corresponden a esta copia.
- Los dos recorridos no son equivalentes: la sección 9 describe sistemas revisados en la copia final de desarrollo que no están completos en el árbol público. La lectura de scripts, escenas y prefabs no certifica una exportación de Windows.

## 1. Abrir y recorrer el proyecto

- Editor: **Unity 6000.3.6f1**. Plataforma objetivo: **Windows**.
- Renderizado: **Built-in Render Pipeline**. Dependencias principales: **Input System**, **Cinemachine**, **AI Navigation** y **uGUI/TextMesh Pro**. El manifiesto y su archivo de bloqueo están en `Packages/`.
- El código de juego está en [`Assets/Soteria/Scripts`](Assets/Soteria/Scripts). La escena principal es [`SoteriaWaterfront.unity`](Assets/Soteria/Scenes/SoteriaWaterfront.unity). El prefab del jugador es `PF_Chimera`; los de enemigos son `PF_Enemy_Basic`, `Drone` y `Tank`.
- Usa **Git LFS** antes de abrir el proyecto para que los modelos, imágenes y demás binarios no queden como archivos de texto de referencia.

```sh
git lfs install
git clone https://github.com/lucasmoralesg20/Project-Chimeric.git
cd Project-Chimeric
git lfs pull
```

Añade la carpeta clonada a Unity Hub, espera a que Unity importe el proyecto y abre [SoteriaWaterfront.unity](Assets/Soteria/Scenes/SoteriaWaterfront.unity). En esta copia pública es la única escena habilitada en [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset). «Download ZIP» en GitHub puede contener referencias de Git LFS en lugar de binarios; no es el paquete jugable de Windows.

| Acción | Control |
| --- | --- |
| Movimiento | WASD |
| Cámara | Ratón |
| Salto | Espacio |
| Esprintar | Shift |
| Dash | E |
| Ataque ligero / encadenar | Clic izquierdo |
| Ataque pesado / descenso de impacto en el aire | Clic derecho |
| Liberar o volver a capturar el cursor | Escape / clic en la vista Game |

**Recorrido sugerido:** rompe un objeto pequeño, observa el indicador de destrucción y continúa hasta subir de nivel. Lee las tres cartas, elige una y observa qué cambia al volver al juego. Acércate a un enemigo con escudo: distingue el momento en que prepara el golpe de aquel en que realmente puede hacer daño. Si el jugador muere, observa que vuelve a empezar sin las mejoras de la partida anterior. No es necesario que aparezca una mejora concreta para seguir el recorrido.

### Comprobar qué versión se está evaluando

Si recibes un ZIP jugable, extráelo completo y abre el ejecutable desde la carpeta extraída. Mantén juntos el ejecutable, `UnityPlayer.dll`, la carpeta `_Data` y los demás archivos exportados. Anota el nombre del paquete y, si está disponible, la revisión de origen; ver `1.0` en la versión del juego no permite distinguir dos exportaciones.

Para comprobar la progresión, rompe un objeto pequeño y luego derrota a un enemigo. El HUD muestra el progreso hacia la siguiente mejora. La consola de Unity o el `Player.log` de una partida de Windows también registran cada premio: `PlayerDestructionPoints.AddPoints` deja constancia de la cantidad, el objeto o enemigo y el total acumulado. Ese total no es el contador hacia el siguiente nivel: este último resta el umbral al subir y conserva el sobrante. Recibir daño reduce la vida, pero no concede puntos de destrucción. Si usas el registro como evidencia, comprueba que pertenece al ejecutable que acabas de probar; una línea de puntos no demuestra por sí sola que se completó la partida.

Para guardar un registro de una sola sesión, abre **Símbolo del sistema** en la carpeta extraída y ejecuta, con el nombre real del ejecutable y un nombre de registro distinto para cada prueba:

```bat
"Chimeric.exe" -logFile "%TEMP%\Chimeric-evaluacion-1.log"
```

Busca «Ganaste» para el premio y «Subiste al nivel» para el nuevo umbral. En el ejemplo de una partida de nivel 1 con 9 puntos acumulados, derrotar un enemigo suma 3: el registro indica **Total: 12**, pero el HUD queda en **nivel 2 y 2/12**. Es el resultado esperado por el código, no una prueba registrada del paquete de entrega.

### Recursos del proyecto Unity

Esta revisión del repositorio contiene los archivos de `Assets`, `Packages` y `ProjectSettings`: scripts, escenas, prefabs, configuración, modelos, los siete FBX de animación del soldado y los paquetes de efectos presentes en Unity. Los recursos conservan sus archivos `.meta` y los binarios se descargan mediante Git LFS.

## 2. Arquitectura: quién decide y quién muestra

| Área | Componentes de entrada | Responsabilidad |
| --- | --- | --- |
| Jugador | `PlayerInput`, `PlayerMovement`, `PlayerRootMotion`, `PlayerAnimation` | Traducir órdenes en movimiento, acciones y animación. |
| Combate | `PlayerAttack`, `AttackHitbox`, `IDamageable` | Abrir la ventana de impacto, encontrar un receptor y resolver el resultado del golpe. |
| Estado del jugador | `PlayerHealth`, `PlayerStamina`, `PlayerDestructionPoints` | Mantener vida, estamina y progreso de la partida. |
| Progresión | `UpgradeData`, `UpgradeMenu`, `UpgradeCard` | Definir mejoras, sortear ofertas, pausar y aplicar la elección. |
| Enemigos | `EnemySpawner`, `EnemyChase`, `EnemyAttack`, `EnemyShield`, `EnemyHealth` | Colocar, perseguir, atacar, defenderse y resolver bajas. |
| Presentación | `PlayerHealthBar`, `StaminaUI`, `PlayerFeedback`, `ThirdPersonCamera`, `EnemyAnimation` | Reflejar el estado sin convertirse en la fuente de verdad de las reglas. |

La **escena** conecta objetos: el HUD, la cámara, el generador y el menú. Los **prefabs** reúnen los componentes reutilizables y sus referencias. Los **ScriptableObjects** de mejora describen opciones; no guardan la partida. Si un comportamiento funciona en un prefab pero no en Waterfront, revisa los valores y referencias sobrescritos en la instancia de escena antes de cambiar código.

## 3. Movimiento, animación y cámara

`PlayerMovement` lee las acciones de entrada y resuelve el movimiento respecto a la cámara. El Rigidbody y las comprobaciones de apoyo determinan cuándo se puede saltar y cuándo se recupera el estado de suelo. `PlayerAnimation` traslada el estado de movimiento al Animator y `PlayerRootMotion` participa en la aplicación del desplazamiento de animación. `ThirdPersonCamera` controla orientación y encuadre; la distancia y el desplazamiento de seguimiento se suavizan al cambiar el tamaño de la quimera.

`PlayerStamina` concentra los costes. El dash exige su coste completo; el ataque base puede gastar lo que queda si la reserva todavía es positiva. La recuperación tiene un retardo después del gasto. Así, que el jugador pueda atacar con poca estamina no significa que también pueda iniciar un dash. La UI representa los valores actuales del componente, no un cálculo separado de los costes.

**Dash animado.** Cuando se acepta el dash, `PlayerMovement` registra una nueva secuencia y su duración física. `PlayerAnimation` usa `DashMotionTime` para sincronizar la entrada, la embestida y la recuperación con el clip del Animator. Si una mejora alarga el dash, normalmente se prolonga la parte central, no las poses de entrada y salida. Si no alcanza la estamina, no se inicia una secuencia ni se dispara esa animación.

**Garras Pegajosas.** La carta desbloquea el salto en pared en `PlayerMovement`. No basta con que el modelo parezca una pared: el collider tocado debe llevar `WallJumpSurface`, el contacto debe ser reciente y su normal debe indicar una superficie adecuada. El deslizamiento limita la caída y el salto empuja en la dirección de la normal, alejando a la quimera de la pared. `PlayerAnimation` usa el estado de deslizamiento para activar la pose de agarre. El salto extra se recupera al tocar suelo. Ese rearme no vuelve a sortear la carta ni elimina el desbloqueo. **Piernas de Kaiju** aumenta la velocidad vertical inicial tanto del salto de suelo como del de pared; el empuje horizontal de pared tiene su propio ajuste.

## 4. De un golpe a un cambio en el juego

1. **Inicio.** `PlayerAttack` comprueba si puede atacar, coordina el gasto e inicia la animación correspondiente. Las ventanas de impacto determinan cuándo los colliders de las manos pueden registrar contactos.
2. **Contacto.** `AttackHitbox` pasa el collider tocado al ataque. El sistema busca el `IDamageable` en el objeto o en sus padres y aplica el filtro de capas. El registro pertenece al receptor, no a cada mano: dos colliders del mismo enemigo pueden representar un único impacto. Una ventana nueva permite volver a golpear al mismo receptor.
3. **Resultado.** `TakeDamage` recibe un `DamageInfo` y devuelve un `DamageResult`. Esto permite distinguir un golpe rechazado, un golpe absorbido por el escudo y un golpe que destruye el objetivo. Un rechazo puede permitir reintentar el contacto en la misma ventana; una absorción cuenta como contacto aceptado aunque no baje la vida.
4. **Destrucción o baja.** `DestructibleObject` desactiva la representación y los colliders originales y crea la versión fracturada. `FracturedDebris` suelta y dispersa los fragmentos; `RendererFade` controla su desvanecimiento antes de retirarlos. El resultado letal da **1 punto** por objeto y **3** por enemigo. Con curación por destrucción, romper el objeto también cura; derrotar al enemigo no activa esa curación.
5. **Feedback.** El ataque confirmado alimenta los efectos de impacto y cámara. El hit-stop es una pausa breve de presentación; no decide por sí solo si el golpe hizo daño.

**Para comprobarlo en el Inspector:** localiza los colliders habilitados por el ataque, sus capas y el receptor que está en el objeto padre. Si un efecto visual aparece pero no baja la vida, sigue primero el resultado del golpe; un escudo que absorbe daño es distinto de una ventana que nunca se abrió.

### Embestida: del contacto del Rigidbody al empuje

Al empezar un dash, `PlayerMovement` abre un registro de impactos distinto del de las manos. Durante el desplazamiento entrega los contactos físicos a `PlayerAttack`: si el receptor acepta el daño, no puede recibir otro golpe de esa misma embestida aunque tenga varios colliders. La embestida usa la misma resolución de bajas y recompensas que el ataque de mano, pero transmite a `EnemyHealth` un indicador de dash y un multiplicador de retroceso. El escudo sigue absorbiendo daño; el dash puede apartar a un soldado aunque la vida no baje. `EnemyKnockback` aplica el desplazamiento, limitado por el espacio navegable. El Inspector de `PF_Chimera` separa el daño y el empuje del dash de su duración y de los parámetros de animación.

### Secuencia ligera y golpe pesado

`PlayerAttack` conecta las acciones de `PlayerControls.inputactions` con los estados de `Quimera.controller`. El clic izquierdo inicia `Light1`; un nuevo clic dentro de la ventana del clip guarda `Light2` o `Light3`, y el Animator mezcla al siguiente paso cuando llega el punto de transición. Mantener pulsado no encadena. Cada enlace tiene su propio umbral para guardar el clic y otro para iniciar la transición; `PF_Quimera_Animada` también concede 0,12 s de margen para continuar al terminar un ataque. Cada paso consume estamina por separado. El clic derecho inicia `Heavy1`, que conserva la variante de torso en movimiento. Otra pulsación pesada puede encadenar `Heavy2`; una pulsación pesada desde `Light3` puede encadenar el remate `Heavy3`.

La ventana que acepta un clic no es la ventana que hace daño. Los estados ligeros usan clips `.anim` editables: `Light1` abre y cierra el collider de la mano derecha; `Light2` hace lo mismo con ambas manos. `Light3` llama a `AreaImpactEvent` una vez por ejecución, y `PlayerAttack` usa el perfil `AreaImpact_Light3` para resolver receptores cercanos y mostrar el efecto. Para revisar el daño, inspecciona el clip enlazado en el Animator, no el FBX de origen. El clip editable de `Heavy3` ejecuta un impacto de área con su propio perfil. El clip editable de `Heavy2` llama a `EnableHandColliders` y `DisableHandColliders` para delimitar el golpe de ambas manos. Los dos colliders comparten el registro de receptores de esa ventana: tocar al mismo enemigo con las dos manos no duplica el daño. Para verificar la secuencia en juego, observa el impacto del segundo pesado por separado del cambio de pose.

**Combate aéreo.** `PlayerAerialCombat` se conecta a `PlayerAttack` y `PlayerMovement`. Los ataques ligeros pueden ralentizar brevemente la caída, con un presupuesto que se recarga al aterrizar. Si hay un dron elegible cerca, `DroneAttackAssist` puede orientar el ligero aéreo hacia él. `PlayerMovement` aplica el ajuste de movimiento y `PlayerAttack` sigue decidiendo si el golpe se acepta; la ayuda no sustituye la ventana de impacto. `PlayerAttack` solo acepta daño contra `DroneBody` desde las manos de `Light1` o `Light2` mientras la quimera sigue en el aire. Los ataques de suelo, la embestida y los impactos de área quedan fuera aunque el efecto visual alcance al dron. Un ataque pesado en el aire puede iniciar `GroundPound_Dive`; el descenso lo ejecuta el movimiento y, al detectar el aterrizaje, la fase `GroundPound_Land` usa su perfil para resolver el impacto en el suelo. La condición de suelo y el evento de aterrizaje son independientes de la animación; comprueba estas conexiones en el prefab antes de interpretar el efecto visual como daño. El remate ligero activa el impacto desde el clip; el descenso lo activa al detectar suelo. Ambos escalan el radio y el desplazamiento del centro con el tamaño de la quimera, no el daño base del perfil. Un efecto visible no demuestra que un receptor haya aceptado daño. Estas conexiones se describen desde el código y los archivos guardados, no desde una prueba de la build de Windows.

## 5. Destrucción, crecimiento y elección de mejora

`PlayerDestructionPoints` comienza con un umbral de 10. Al cruzarlo, mantiene los puntos sobrantes, incrementa el nivel, multiplica la escala de la quimera por 1,10 e incrementa el umbral en un 20 % redondeado hacia arriba. En Waterfront, el HUD refleja el progreso y un evento activa el panel tras un retardo de 0,6 segundos de tiempo real. **Ejemplo:** si tienes 9/10 y un enemigo aporta 3, la quimera sube a nivel 2 y quedan 2/12 hacia el siguiente nivel.

`UpgradeMenu` copia el catálogo y sortea tres cartas sin repetir en la misma oferta. Cada `UpgradeCard` muestra nombre, descripción y valor; el botón pasa el `UpgradeData` al menú para que se lo aplique al componente responsable. Las mejoras marcadas `onlyOnce` dejan de aparecer tras elegirlas durante esa partida. El catálogo contiene mejoras de vida máxima y regeneración, curación por destrucción, capacidad y regeneración de estamina, salto, duración del dash y salto en pared.

Antes de pausar, el menú cancela el hit-stop para no guardar una escala de tiempo temporalmente reducida. Guarda la escala anterior, pausa y libera el cursor; al aceptar la elección, se cierra y restaura tiempo y cursor. Los parámetros modificados pertenecen a la partida y no se escriben en el catálogo.

### Vida, HUD y reinicio

`PlayerHealth` emite `HealthChanged` para que `PlayerHealthBar` dibuje el valor. Una mejora de +20 de vida máxima aumenta también en 20 la vida actual: Waterfront empieza con 200 de vida máxima; por ejemplo, **160/200 pasa a 180/220**, por lo que siguen faltando 40 puntos. No es lo mismo que curar a tope. La curación tiene como límite la vida máxima y no revive al jugador.

Al llegar a cero, `PlayerHealth` detiene movimiento y ataque y recarga la escena. El desarrollador comprobó que las mejoras no persisten al morir. Eso no convierte una recarga manual ni la opción de rellenar vida en pruebas equivalentes del reinicio de partida.

## 6. Enemigos: aparición, persecución y ataque

**Aparición del soldado.** `EnemySpawner` ajusta por separado el tope de enemigos vivos y el intervalo entre intentos de aparición. En Waterfront, el tope de soldados vivos pasa de 2 a 15 durante diez minutos de juego y el intervalo entre intentos baja de 5 a 1 segundo. A los cinco minutos el tope es 8: no es un número garantizado ni una regla de victoria. Drones y tanques tienen cupos propios. Cada candidato necesita espacio libre y una ruta completa por NavMesh usando el tipo y la máscara de navegación del prefab. Con el menú pausado, los relojes no avanzan.

**Retirada por distancia.** Si un enemigo vivo queda demasiado lejos en horizontal, `EnemySpawner` lo retira y libera su cupo sin emitir `EnemyHealth.Died` ni conceder puntos. Una baja también libera cupo, pero un premio requiere que `PlayerAttack` confirme un golpe letal atribuido al jugador. Que desaparezca un enemigo no basta para contar una baja.

**Persecución.** `EnemyChase` dirige al agente hacia el entorno del jugador y deja de perseguir durante estados incompatibles, como un ataque o el retroceso. Si un enemigo no aparece, el primer lugar para mirar es el spawner y su ruta; si aparece pero no llega, revisa al agente y su estado de persecución.

**Ataque.** `EnemyAttack` distingue guardia, preparación, golpe activo y recuperación. La preparación comprueba distancia, desnivel y ruta navegable. El golpe solo puede resolver daño durante su ventana activa y al tocar un collider válido del jugador. Dos enemigos pueden conectar casi juntos y producir una sola reducción visible: `PlayerHealth` comparte un breve intervalo entre daños aceptados.

**Escudo y animación.** `EnemyShield` protege mientras está intacto y el enemigo no está en su fase activa; el golpe que lo rompe no transfiere el exceso a la vida. `EnemyAnimation` sincroniza el avance del clip con la fase del ataque y muestra reacciones de impacto y de muerte. El controlador visual no reemplaza la regla de cuándo está habilitada la hitbox. Los dos clips de martillo comparten el reloj de fases de `EnemyAttack`. En la fase activa, `EnemyAnimation` recorre el segmento del 25 % al 65 % de cada clip mediante `AttackTime`. Cambiar la duración de la fase estira la animación y la ventana de impacto; cambiar el límite de un clip solo ajusta qué poses se ven durante la fase.

### Dron y tanque: refuerzos con horarios propios

Waterfront combina tres tipos: soldado con escudo, dron y tanque. El generador conserva la rampa del soldado y habilita dos grupos adicionales:

| Grupo | Primer minuto habilitado | Tope del grupo | Intervalo entre intentos |
| --- | --- | --- | --- |
| Dron | 2 | 3 | De 20 a 8 segundos |
| Tanque | 4 | 2 | De 30 a 14 segundos |

Cada grupo acelera durante los cuatro minutos siguientes a su activación. Son valores del Inspector de Waterfront, no promesas de que aparezca exactamente un enemigo en ese instante: el generador todavía comprueba cupos, espacio y ruta en NavMesh. El reloj mide tiempo de partida y se detiene con la pausa.

- **Dron.** [`DroneFollow`](Assets/Soteria/Scripts/Enemies/DroneFollow.cs) usa el agente de NavMesh para acercarse y orbitar alrededor del jugador. [`DroneShooter`](Assets/Soteria/Scripts/Enemies/DroneShooter.cs) actúa durante la órbita: comprueba distancia y orientación, traza un rayo y aplica daño si el primer impacto válido corresponde a la vida del jugador. El `LineRenderer` dibuja el disparo; no causa daño. Al morir, `EnemyHealth` delega en `DroneBody`, que interrumpe el movimiento visual de flotación y activa la caída y el fundido.
- **Tanque.** [`TankAttack`](Assets/Soteria/Scripts/Enemies/TankAttack.cs) usa el NavMesh para acercarse. Al entrar en alcance se detiene, se orienta y entra en una fase de carga con un efecto de partículas asignado en el prefab. Al disparar toma como destino un punto del NavMesh cercano al jugador; el proyectil visual de **DOTween** describe un arco hasta ese punto. Al llegar, el código resuelve una sola vez el área de efecto y agrupa los colliders por receptor. Puede dañar al jugador y destruir props. Un prop destruido por el tanque no pasa por la rama de recompensas de `PlayerAttack`.

En el Inspector de `SoteriaWaterfront`, revisa los campos `drones` y `tanks` de `EnemySpawner`. El dron y el tanque colocados en la escena están desactivados. En partida llegan mediante los grupos de refuerzo; el generador asigna el objetivo después de instanciarlos. `DroneShooter` resuelve esa referencia en `Update`, no en `Awake`. En los prefabs quedan los puntos de origen, los efectos y las capas de daño. Esta descripción se basa en la configuración guardada y el código; no certifica la ejecución de la build.

### Qué cambia al moverse frente a cada enemigo

- **Soldado:** separa la guardia del golpe activo. El instante en que baja el escudo abre una oportunidad para dañar su vida; golpear el escudo y golpear al soldado no son el mismo resultado.
- **Dron:** el agente navega sobre la malla, mientras `DroneBody` calcula la altura visual a partir de la cápsula escalada de la quimera. Crecer altera esa referencia; saltar no arrastra al dron hacia arriba. Para dañarlo, la quimera tiene que conectar un ligero en el aire.
- **Tanque:** durante la carga todavía puede cambiar el punto al que apunta. Al disparar fija un punto del suelo; el proyectil no persigue después al jugador. Salir del área antes de la explosión evita el impacto si se queda fuera del radio. Si la explosión destruye un objeto, no es una ruptura atribuida al jugador.

## 7. Puntos de inspección para la evaluación

En la jerarquía de Waterfront, selecciona `Chimera`, instancia de [PF_Chimera](Assets/Soteria/Prefabs/Characters/PF_Chimera.prefab), para revisar movimiento y vida. Abre el hijo `Model_Animado`, instancia anidada de [PF_Quimera_Animada](Assets/Soteria/Prefabs/Characters/PF_Quimera_Animada.prefab), para revisar `PlayerAttack`, los tiempos del combo y el Animator. Comprueba primero la instancia de escena: su vida máxima puede sobrescribir la del prefab o el valor por defecto del script.

Para seguir la sacudida de cámara, busca la señal de `PlayerFeedback` y su suscriptor [CameraImpactFeedback](Assets/Soteria/Scripts/Feedback/CameraImpactFeedback.cs). Este emite un impulso de Cinemachine desde **Main Camera** que recibe **CM_Chimera**. Un aterrizaje fuerte puede recorrer esa misma cadena sin dañar a nadie. Para comprobar un golpe, contrasta la reacción con el resultado del receptor, el cambio de vida o, si hubo una baja o ruptura, el registro de puntos.

| Si quieres comprobar… | Dónde mirar primero |
| --- | --- |
| Qué controla el jugador y qué detecta como suelo | `PlayerControls.inputactions`, `PF_Chimera`, Rigidbody, capas y configuración de suelo. |
| Qué fue un golpe real | `PlayerAttack`, eventos de animación, colliders de las manos y `DamageResult`. |
| Por qué una pared no permite saltar | Bandera de desbloqueo, `WallJumpSurface` en el collider exacto y estado de movimiento. |
| Por qué no se abre el panel | `PlayerDestructionPoints`, umbral y conexión de `onLevelUp` con el panel en Waterfront. |
| Por qué una carta no modifica el HUD | Botón → `UpgradeCard` → `UpgradeMenu` → componente del jugador → evento y suscriptor visual. |
| Por qué no aparece o no ataca el soldado | `EnemySpawner`, NavMesh, agente de `PF_Enemy_Basic` y fase de `EnemyAttack`. |
| Cuándo se habilitan los refuerzos | `EnemySpawner` en Waterfront: horario, tope y ritmo de `drones` / `tanks`. |
| Qué conecta cada refuerzo con el jugador | Asignación del objetivo al crear el prefab, `DroneFollow`, `TankAttack` y capas de daño. |
| Por qué la embestida aparta sin bajar vida | Contacto físico, `DamageInfo.IsDash`, escudo en `EnemyHealth` y desplazamiento de `EnemyKnockback`. |

## 8. Alcance y recursos

Waterfront configura tres tipos de enemigo: soldado con escudo, dron y tanque. Los dos clips de martillo son variantes de ataque del mismo soldado, no tipos adicionales. La destrucción descrita aquí corresponde a objetos con reemplazo fracturado, no a un sistema general de colapso estructural de la ciudad. El reinicio al morir tampoco equivale a una condición de victoria. Se documenta lo conectado en la escena; la confirmación del reinicio de mejoras es una observación de juego, no una validación independiente de todas las cartas ni de la build de entrega.

Conserva los archivos `.meta` junto a sus recursos, porque Unity guarda las referencias por GUID. Las cachés, ajustes de usuario, logs y builds no son código fuente. Los recursos Kenney incluyen sus avisos CC0. Los modelos, fuentes y efectos de terceros deben instalarse o distribuirse según la licencia de cada recurso; que Unity pueda importarlos no implica permiso para publicar sus fuentes.

## 9. Recorrido del candidato de Windows

Esta sección describe la integración en la copia final de desarrollo de Unity. Los nombres de scripts permiten localizarlos en esa copia; no se presentan como enlaces a archivos que aún no forman parte del repositorio público. Los comportamientos se describen según código, escena y referencias guardadas, salvo donde se indique evidencia de ejecución.

### Inicio, pausa y retorno

`ChimericTitle` es la primera escena de la configuración de desarrollo y `SoteriaWaterfront` la segunda. `ChimericTitleScreen.StartGame` comprueba que Waterfront esté habilitada y la carga por nombre. En Waterfront, Escape abre la pausa y **Reanudar** devuelve el control sin reiniciar la partida. Si `PlayerHealth` emite `Died`, `PauseDeathMenu` cambia ese mismo panel a **Game Over**: **Reiniciar** recarga Waterfront y la opción de volver al inicio abre la escena de índice 0. El efecto de interferencia usa tiempo no escalado, de modo que puede reproducirse con la partida detenida. El ciclo para comprobar el paquete es **inicio → jugar → pausa → inicio → jugar**; morir y reiniciar es una comprobación distinta.

### Crecimiento, acciones activas y HUD

El umbral de destrucción sigue conectando una baja o ruptura atribuida a la quimera con crecimiento y cartas. `PlayerDestructionPoints` espera antes de lanzar `onLevelUp`; si la partida ya está pausada, no superpone la oferta a otro menú. `UpgradeMenu` entrega cada mejora al componente que la ejecuta. Las acciones activas requieren su carta antes de responder a su tecla:

| Acción | Entrada | Qué hace el código |
| --- | --- | --- |
| **Escudo Etéreo** | **Q** | `PlayerShield` mantiene la protección durante 3 s. `PlayerHealth` rechaza daño durante ese intervalo; el efecto visible no decide el bloqueo. La recarga configurada es de 15 s después de que termina la protección. |
| **Erupción de Cristales** | **R** | `PlayerCrystalBurst` dispara cuatro pulsos separados por 0,45 s. `PlayerAttack` resuelve cada pulso con `AreaImpact_CrystalBurst`; la recarga de 15 s empieza tras el último pulso. |

Son dos desbloqueos separados, no una ranura de equipamiento compartida. `WaterfrontHUD` lee el estado de las acciones, la recarga del dash y el tiempo activo que mantiene `EnemySpawner`. No decide cuándo se puede usar una acción. El reinicio de Waterfront vuelve a crear los componentes que contienen los desbloqueos de la partida.

### Refuerzos y entorno

En la escena de desarrollo, el dron y el tanque habilitan sus primeros intentos a los **4** y **6 minutos de juego activo**, respectivamente. La pausa no cuenta y el primer intento no garantiza aparición. El registro del Editor contiene recompensas por bajas de los tres tipos de enemigo; eso confirma que se registraron bajas, no que la exportación de Windows haya pasado la prueba.

Los objetos pequeños se reemplazan por su versión fracturada. En edificios preparados, `BuildingDestruction` registra sectores con vida propia. Cuando se rompe el número de sectores exigido por el umbral del prefab, se liberan los restantes de abajo hacia arriba y se deshabilita el obstáculo de navegación asociado. El umbral decide cuándo cae el conjunto: no calcula tensiones estructurales. Para comprobarlo, distingue una rotura parcial del derrumbe y observa si el espacio antes bloqueado se abre después; no todos los edificios tienen por qué usar ese prefab.

### Cómo se combinan las mejoras

- **Embestida Demoledora.** La carta activa `UnlockDashDestruction` en `PlayerAttack`. Al tocar un `IDestructible`, el dash puede enviar `DamageInfo.BreaksDestructible` y reducir a cero la vida restante del objeto o del sector. El edificio sigue exigiendo que la quimera haya alcanzado el **nivel 11**: la carta no evita ese filtro ni derriba el edificio entero con un solo contacto. La cantidad de sectores necesaria sigue dependiendo del umbral del prefab.
- **Destrucción es Vida.** Cada elección aumenta en 5 la curación por destruir. El resultado letal de un objeto simple llama a `PlayerHealth.HealOnDestruction` desde `PlayerAttack`; para un edificio lo hace `BuildingDestruction` una vez en la secuencia de derrumbe, no por cada sector. La vida nunca supera el máximo.
- **Brasas Persistentes.** Antes de sortear las cartas, `UpgradeMenu` comprueba `PlayerAttack.HasBurnSource`. Solo ofrece esta mejora si existe una forma de aplicar quemadura (manos, dash o descenso de impacto). Cada elección añade un segundo a la duración del estado; por sí sola no desbloquea una fuente de quemadura.

El nivel también organiza la preparación de recursos: al alcanzar el **nivel 10**, `PlayerDestructionPoints` inicia la precarga de geometrías fracturadas en un radio de 60 m mediante `Resources.LoadAsync`. Se comparte el recurso entre edificios del mismo diseño y se siguen buscando edificios cercanos; esto no cambia aún sus colliders intactos. Así se intenta evitar cargar toda la geometría de derrumbe en el primer impacto válido. La mejora de rendimiento no se cuantifica aquí sin una medición en ejecución.

### Sonido y señales de juego

`AudioManager` carga sus bancos de sonido y conserva el servicio al cambiar de escena. Los eventos `PlayFootstep` de caminar y correr indican cuándo apoya una pata. `PlayerRootMotion` solo solicita ese sonido si hay movimiento en el suelo, no durante un dash, y si el evento corresponde al estado de locomoción activo. Esto evita usar la velocidad o el audio como sustituto de la ventana de daño: el sonido informa de lo que ocurre, mientras las reglas de combate resuelven el contacto por separado.
