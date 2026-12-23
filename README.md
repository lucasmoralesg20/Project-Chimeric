# Project: Chimeric

Juego de acción y supervivencia en tercera persona para Windows. El jugador controla a una quimera que recorre **Soteria Waterfront**, una isla urbana dividida por un río. Destruir objetos y derrotar enemigos permite crecer y elegir mejoras. El soldado, el dron y el tanque obligan a alternar ataques terrestres, aéreos y desplazamientos.

MVP del trabajo final de máster de **Lucas Morales Guzmán** en la Universitat Oberta de Catalunya.

- [Instalación y arranque](#instalación-y-arranque)
- [Controles](#controles)
- [Escenas y configuración](#escenas-y-configuración)
- [Sistemas y referencia de scripts](#sistemas-y-referencia-de-scripts)
- [Recorrido de verificación](#recorrido-de-verificación)
- [Recursos y créditos](#recursos-y-créditos)

## Instalación y arranque

| Requisito | Uso |
| --- | --- |
| Unity **6000.3.6f1** y C# | Editor indicado en [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt). El proyecto usa **Built-in Render Pipeline**. |
| Git y Git LFS | Descarga del proyecto y de los binarios, entre ellos FBX, texturas, audio y vídeo. |
| Input System **1.18.0** | Acciones de teclado y ratón. |
| Cinemachine **3.1.8** | Seguimiento en tercera persona, colisión de cámara e impulsos. |
| AI Navigation **2.0.17** | Bake del NavMesh, agentes y obstáculos. |
| uGUI **2.0.0** y TextMesh Pro | HUD, cartas, inicio, pausa y fin de partida. |
| DOTween | Animaciones de feedback, del dron y del proyectil del tanque. Está incluido en [Assets/Plugins](Assets/Plugins). |

El [manifiesto](Packages/manifest.json) y el [archivo de bloqueo](Packages/packages-lock.json) describen las dependencias. El paquete de Unity MCP incluido en `Packages` corresponde al flujo de trabajo del editor.

```bash
git lfs install
git clone https://github.com/lucasmoralesg20/Project-Chimeric.git
cd Project-Chimeric
git lfs pull
```

1. Añade la carpeta clonada a Unity Hub y espera a que termine la importación. Usa el clon de Git para abrir el proyecto completo, ya que el ZIP automático de GitHub puede contener punteros de LFS.
2. Abre [ChimericTitle.unity](Assets/Soteria/Scenes/ChimericTitle.unity), entra en Play y pulsa el botón de inicio. Para revisar los sistemas directamente, abre [SoteriaWaterfront.unity](Assets/Soteria/Scenes/SoteriaWaterfront.unity) y entra en Play desde ahí.
3. Para exportar, selecciona Windows en **File → Build Profiles** y conserva el orden de escenas indicado en [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset). Si recibiste un paquete ejecutable, extráelo completo y abre el `.exe` junto a `UnityPlayer.dll` y la carpeta `_Data` del juego.

## Controles

Las acciones del mapa `Player` están en [PlayerControls.inputactions](Assets/Soteria/Input/PlayerControls.inputactions). Los componentes de la interfaz y de cámara gestionan Escape y la captura del cursor.

| Entrada | Acción | Comportamiento |
| --- | --- | --- |
| **W A S D** | `Move` | Mueve a la quimera respecto a la orientación horizontal de la cámara. |
| **Ratón** | `Look` | Gira la cámara con el cursor capturado. |
| **Shift** mantenido | `Sprint` | Esprinta al desplazarte mientras haya estamina. Saltar durante el sprint conserva impulso. |
| **Espacio** | `Jump` | Salta desde el suelo. Con **Garras Pegajosas**, permite saltar desde una pared habilitada durante un contacto válido. |
| **E** mientras te mueves con **W A S D** | `Dash` | Embestida terrestre con daño y empuje por contacto. Requiere apoyo, recarga lista y estamina suficiente. |
| **Clic izquierdo** | `Attack` | Ataque ligero. Encadena con clics nuevos dentro de la ventana del combo. En el aire permite los dos primeros ligeros. |
| **Clic derecho** | `HeavyAttack` | Ataque pesado. Encadena los dos pesados desde reposo o remata el tercer ligero. En el aire inicia el descenso de impacto. |
| **Q** | `ActiveAbility1` | **Escudo Etéreo** tras elegir su carta. Bloquea daño durante **3 s** y recarga **15 s** desde que termina la protección. |
| **R** | `ActiveAbility2` | **Erupción de Cristales** tras elegir su carta. Lanza **4 pulsos** separados por **0,45 s** y recarga **15 s** desde el último. |
| **Esc** | Pausar / reanudar | Abre la pausa en Waterfront o reanuda desde ese panel. La elección de cartas y Game Over tienen sus propios botones. |
| **Clic izquierdo en la vista Game** | Recuperar el cursor | Captura el cursor si quedó libre durante el juego activo. |
| **Clic en los botones** | Interfaz | Iniciar o salir desde el título, elegir carta, reanudar, reiniciar tras morir o volver al título desde el panel de partida. |

## Escenas y configuración

| Escena | Responsabilidad |
| --- | --- |
| [ChimericTitle](Assets/Soteria/Scenes/ChimericTitle.unity) · índice 0 | Inicio del ejecutable. La secuencia de arranque da paso a la cámara de seguridad. El botón de inicio carga Waterfront. |
| [SoteriaWaterfront](Assets/Soteria/Scenes/SoteriaWaterfront.unity) · índice 1 | Partida en la ciudad. Conecta jugador, cámara, HUD, cartas, enemigos, navegación, agua y destrucción. |

- [PF_Chimera](Assets/Soteria/Prefabs/Characters/PF_Chimera.prefab) contiene la raíz física, `PlayerInput` y las reservas del jugador. [PF_Quimera_Animada](Assets/Soteria/Prefabs/Characters/PF_Quimera_Animada.prefab) reúne el modelo animado, el combate y las manos. Su [Animator Controller](Assets/Soteria/Art/Characters/Quimera/Quimera.controller) conecta estados y clips.
- Los prefabs de [soldado](Assets/Soteria/Prefabs/Enemies/PF_Enemy_Basic.prefab), [dron](Assets/Soteria/Prefabs/Enemies/Drone.prefab) y [tanque](Assets/Soteria/Prefabs/Enemies/Tank.prefab) contienen su comportamiento. `EnemySpawner` y `NavMesh Surface` están en Waterfront.
- Revisa la **instancia de Waterfront** al ajustar valores. Empieza con **200 de vida** y **80 de estamina**, valores sobrescritos en la escena. El dash dura **0,4 s** y tiene **2 s** de recarga configurada.
- Las máscaras del Inspector determinan apoyo, obstáculos y objetivos válidos. En [TagManager.asset](ProjectSettings/TagManager.asset) figuran las capas `Player`, `Water` y `Debris`. La raíz del jugador usa el tag `Player`. `CM_Chimera` evita obstáculos de `Default` e ignora el tag `Enemy`.
- Unity enlaza recursos mediante GUID. Mueve o renombra los archivos desde el editor para conservar sus `.meta`. Revisa referencias y bake del NavMesh cuando modifiques terreno, obstáculos o configuración de los agentes.

## Sistemas y referencia de scripts

El código del juego está en [Assets/Soteria/Scripts](Assets/Soteria/Scripts). Las partes `PlayerAttack.*.cs` y `PlayerMovement.Jump.cs` comparten su clase con el componente principal.

### Movimiento y cámara

`PlayerMovement` lee las acciones y ajusta el `Rigidbody` en `FixedUpdate`. La comprobación de suelo gobierna el salto y el evento `Landed`. Los clips aportan desplazamiento horizontal en los estados autorizados. El daño del dash se evalúa por colisiones durante la embestida activa, con un impacto aceptado por receptor.

Para el salto en pared, el collider exacto necesita `WallJumpSurface` y una normal casi horizontal. La quimera puede deslizarse y saltar alejándose en dirección de esa normal. El salto de pared se rearma al aterrizar. Si la quimera se sumerge, el juego bloquea temporalmente el control, funde a negro y la recoloca en suelo seguro con la partida en curso.

| Script | Función y puntos de entrada |
| --- | --- |
| [PlayerMovement.cs](Assets/Soteria/Scripts/Player/PlayerMovement.cs) | Lee movimiento, salto, sprint y dash. `FixedUpdate` resuelve velocidad y giro, `StartDashIfReady` valida el dash y el contacto se delega a `PlayerAttack`. |
| [PlayerMovement.Jump.cs](Assets/Soteria/Scripts/Player/PlayerMovement.Jump.cs) | Comprueba apoyo, prepara y lanza el salto, registra contactos de pared y emite `Landed`. `TryGetGroundBelow` sirve también a los ataques aéreos y la recuperación. |
| [WallJumpSurface.cs](Assets/Soteria/Scripts/Player/WallJumpSurface.cs) | Marca el objeto que contiene un collider apto para el salto en pared. |
| [PlayerAnimation.cs](Assets/Soteria/Scripts/Player/PlayerAnimation.cs) | Traduce movimiento, salto, pared y dash a estados, parámetros y tiempos del Animator. `PlayAbilityRoar` activa el rugido de habilidades. |
| [PlayerRootMotion.cs](Assets/Soteria/Scripts/Player/PlayerRootMotion.cs) | `OnAnimatorMove` delega el movimiento del clip en `PlayerMovement`. `PlayFootstep` escucha los eventos de caminar y correr y valida el apoyo, el movimiento y el estado de animación. |
| [PlayerWaterRecovery.cs](Assets/Soteria/Scripts/Player/PlayerWaterRecovery.cs) | Guarda poses seguras de suelo seco y detecta inmersión. `Recover` controla el fundido y pide a movimiento y cámara restaurar la posición. |
| [ThirdPersonCamera.cs](Assets/Soteria/Scripts/Rendering/ThirdPersonCamera.cs) | Lee `Look`, limita la inclinación, captura el cursor y ajusta altura y distancia al crecer. `SnapToTarget` fuerza el encuadre tras la recuperación. |

### Combate de la quimera

En suelo, los combos son **Light1 → Light2 → Light3** con tres clics izquierdos y **Heavy1 → Heavy2** con dos derechos. Desde `Light3`, un clic derecho a tiempo permite el remate `Heavy3`. El primer tiempo de cada enlace indica cuándo se puede guardar el siguiente clic. El segundo indica cuándo puede empezar la transición. Se reserva un solo ataque siguiente y la estamina se gasta al iniciarlo.

`Light1` y `Light2` pueden usar la capa superior del Animator en el aire. La reserva de caída lenta se restablece al aterrizar. Cerca de un dron, la asistencia ajusta el movimiento y el alcance durante la ventana de las manos. El receptor del dron admite únicamente los contactos de Light1 y Light2 en el aire: el daño de suelo, dash y áreas no lo afecta aunque coincida visualmente. Un pesado en el aire inicia el descenso de impacto y el área se aplica cuando `Landed` confirma el suelo. `Light3` y `Heavy3` producen su área desde un evento del clip.

1. El clic entra en `PlayerAttack`. El componente valida el estado de movimiento, el Animator y la estamina antes de comenzar el ataque.
2. Un evento de animación abre la ventana de las manos. `AttackHitbox` manda el contacto a `TryDamageTarget`, que filtra la capa y busca `IDamageable` en el objeto tocado o sus padres. `Heavy2` comprueba también un volumen corto frente al torso mientras las dos manos están activas.
3. El receptor procesa `DamageInfo` y devuelve `DamageResult`. Ambas manos comparten el registro por receptor y ventana. Un rechazo libera el registro para reintentar el contacto. El daño a un escudo cuenta como impacto aplicado.
4. `HitConfirmed` conecta impactos de mano y área con el feedback. Las bajas y roturas simples atribuidas a la quimera dan puntos. La consulta `AreaDamage` también sirve al tanque con sus propios filtros y reglas.

| Script | Función y puntos de entrada |
| --- | --- |
| [PlayerAttack.cs](Assets/Soteria/Scripts/Player/PlayerAttack.cs) | Recibe los clics. `TryAttack`, `RequestAttack`, `StartAttack` y `FinishAttack` controlan entrada, coste y cierre. |
| [PlayerAttack.Combo.cs](Assets/Soteria/Scripts/Player/PlayerAttack.Combo.cs) | `GetComboContinuation` define las rutas. `TryQueueAttack` guarda el clic y `PlayQueuedAttack` lo ejecuta al alcanzar la transición. |
| [PlayerAttack.Animation.cs](Assets/Soteria/Scripts/Player/PlayerAttack.Animation.cs) | Selecciona estados y capas del Animator, mezcla el torso con la locomoción y detecta entrada, salida y retorno de los ataques. |
| [PlayerAttack.Hitboxes.cs](Assets/Soteria/Scripts/Player/PlayerAttack.Hitboxes.cs) | Expone `EnableHandColliders`, `DisableHandColliders` y sus variantes por mano para los clips. `TryDamageTarget` resuelve el contacto y `CheckHeavy2CloseContacts` cubre el alcance corto. |
| [PlayerAttack.Damage.cs](Assets/Soteria/Scripts/Player/PlayerAttack.Damage.cs) | Resuelve daño, receptores, escalado de áreas, empuje y recompensa. `AreaImpactEvent`, `ApplyAreaImpact` y `TryDamageDashContact` son las entradas para impactos de área y dash. |
| [PlayerAttack.Burn.cs](Assets/Soteria/Scripts/Player/PlayerAttack.Burn.cs) | Desbloquea quemadura por ligeros, rastro de dash y fuego al aterrizar. `IgniteEnemy` inicia el estado y `ApplyBurnTick` aplica y atribuye el daño periódico. |
| [PlayerAerialCombat.cs](Assets/Soteria/Scripts/Player/PlayerAerialCombat.cs) | `TryStartGroundPound` inicia el descenso. `AdjustAirVelocity` controla la caída y `OnLanded` resuelve el área y la recuperación. |
| [DroneAttackAssist.cs](Assets/Soteria/Scripts/Player/DroneAttackAssist.cs) | Ayuda serializable de los ligeros aéreos. `BeginAttack` selecciona un dron próximo, `GuideMovement` orienta y acerca dentro de sus límites y `InReach` comprueba el alcance de la mano. |
| [AttackHitbox.cs](Assets/Soteria/Scripts/Combat/AttackHitbox.cs) | Reenvía `OnTriggerEnter` y `OnTriggerStay` de cada mano a `PlayerAttack`. |
| [IDamageable.cs](Assets/Soteria/Scripts/Combat/IDamageable.cs) | Define `TakeDamage(DamageInfo)`, el contrato de jugadores, enemigos y destruibles. |
| [DamageInfo.cs](Assets/Soteria/Scripts/Combat/DamageInfo.cs) | Datos del golpe, incluidos atacante, cantidad, punto, dirección, collider y banderas de dash, quemadura y rotura directa. |
| [DamageResult.cs](Assets/Soteria/Scripts/Combat/DamageResult.cs) | Distingue daño a vida y escudo, rotura de escudo y destrucción. `WasApplied` indica que se aplicó daño a vida o escudo. |
| [AreaDamage.cs](Assets/Soteria/Scripts/Combat/AreaDamage.cs) | `Apply` busca colliders en una esfera y procesa una vez cada receptor según los filtros del llamador. |
| [AreaImpactProfile.cs](Assets/Soteria/Scripts/Combat/AreaImpactProfile.cs) | `ScriptableObject` con radio, daño, empuje, desplazamiento, VFX y sonido. Hay perfiles para Light3, Heavy3, descenso de impacto y cristales. |
| [DashFirePatch.cs](Assets/Soteria/Scripts/Combat/DashFirePatch.cs) | Parche temporal de dash y descenso de impacto. `Initialize` ajusta el visual al suelo y su trigger aplica quemadura al enemigo que entra. |

### Vida, estamina, progreso y habilidades

La estamina es compartida. `TrySpend` cobra el coste completo del dash. `TrySpendUpTo` permite atacar con una reserva positiva y gasta hasta el coste del ataque. Sprint drena la reserva al desplazarse y, si llega a agotarse, espera a recuperar la reserva mínima de sprint. La regeneración comienza tras el retardo desde el último gasto.

Un objeto simple destruido aporta **1 punto** y una baja enemiga **3 puntos** cuando se atribuyen a la quimera. El primer umbral es **10**. Cada nivel multiplica la escala por **1,10** y aumenta el umbral un **20 %**, redondeado hacia arriba. Si el HUD está en **9/10** y eliminas un enemigo, el registro acumulado pasa a **12** y quedan **2/12** hacia el siguiente nivel. El nivel abre la oferta tras **0,6 s** de tiempo real y espera si la partida está pausada.

El menú sortea tres cartas distintas. Las cartas de selección única salen del sorteo después de elegirse. El menú cancela el hit-stop al abrirse, pausa y libera el cursor. Al elegir, aplica el efecto al componente responsable, restaura el tiempo y captura el cursor. Reiniciar Waterfront vuelve a crear los valores de partida.

| Script | Función y puntos de entrada |
| --- | --- |
| [PlayerHealth.cs](Assets/Soteria/Scripts/Player/PlayerHealth.cs) | `TakeDamage` valida daño, protección e intervalo entre impactos. Mantiene vida, regeneración y curación por destrucción. Emite `HealthChanged`, `DamageTaken` y `Died`. |
| [PlayerStamina.cs](Assets/Soteria/Scripts/Player/PlayerStamina.cs) | Mantiene reserva, máximo y regeneración. Expone `TrySpend`, `TrySpendUpTo` y `TryDrain` y avisa con `StaminaChanged`. |
| [PlayerDestructionPoints.cs](Assets/Soteria/Scripts/Player/PlayerDestructionPoints.cs) | `AddPoints` incrementa progreso y total, conserva excedente, sube el nivel, hace crecer a la quimera y programa `onLevelUp`. En nivel 10 inicia la precarga de fracturas. |
| [UpgradeData.cs](Assets/Soteria/Scripts/UI/UpgradeData.cs) | Define `UpgradeType` y el asset con título, descripción, valor y selección única por partida. |
| [UpgradeMenu.cs](Assets/Soteria/Scripts/UI/UpgradeMenu.cs) | Filtra y sortea cartas, administra la pausa y dirige `ChooseUpgrade` al componente responsable. |
| [UpgradeCard.cs](Assets/Soteria/Scripts/UI/UpgradeCard.cs) | `ShowUpgrade` rellena el título y la descripción. `Choose` entrega el asset seleccionado al menú. |
| [PlayerShield.cs](Assets/Soteria/Scripts/Player/PlayerShield.cs) | `UnlockShield` fija la duración. Q activa la protección y su efecto. `PlayerHealth` consulta `IsActive` al recibir daño. |
| [PlayerCrystalBurst.cs](Assets/Soteria/Scripts/Player/PlayerCrystalBurst.cs) | `UnlockBurst` fija los pulsos. `PlayBurst` ejecuta la secuencia alrededor de la quimera y comienza la recarga al terminar. |

#### Catálogo de Waterfront

Las **19 cartas** se asignan a `UpgradeMenu.availableUpgrades` desde la escena. Sus parámetros se editan en [Assets/Soteria/Scripts/UI/Upgrades](Assets/Soteria/Scripts/UI/Upgrades).

| Mejora | Efecto por elección | Selección |
| --- | --- | --- |
| Esencia Rúnica | +20 de vida máxima y +20 de vida actual. | Repetible |
| Regeneración Celular | +1 de vida regenerada por segundo. | Repetible |
| Destrucción es Vida | +5 de curación por objeto simple destruido por la quimera o por derrumbe completo. | Repetible |
| Sobrecarga Rúnica | +20 de estamina máxima. | Repetible |
| Fuente de Destrucción | +5 de estamina regenerada por segundo. | Repetible |
| Piernas de Kaiju | +2 de potencia de salto. | Repetible |
| Embestida Colosal | +0,1 s de duración del dash. | Repetible |
| Garras Pegajosas | Habilita el salto en paredes marcadas. | Una vez |
| Escudo Etéreo | Activa la habilidad de protección en Q. | Una vez |
| Erupción de Cristales | Activa la habilidad de área en R. | Una vez |
| Garras de Kaiju | +25 puntos porcentuales al multiplicador de empuje de los golpes de mano. | Repetible |
| Ondas de Ruina | +20 puntos porcentuales al multiplicador de daño de área de la quimera. | Repetible |
| Huella Ígnea | El dash deja parches de fuego de 3 s. | Una vez |
| Garras Incandescentes | Los ligeros que dañan a enemigos pueden encenderlos. | Una vez |
| Brasas Persistentes | +1 s de duración de quemadura. Entra al sorteo cuando ya se desbloqueó una fuente de fuego. | Repetible |
| Caída Meteórica | El descenso de impacto deja parches de fuego de 3 s. | Una vez |
| Cazatormentas | +4 de daño en los ligeros aéreos. | Una vez |
| Embestida Demoledora | El dash agota la vida restante de un objeto destructible o sector admitido. | Una vez |
| Garras de Destrucción | +4 de daño con ligeros contra destruibles. Los pesados del combo agotan la vida del objeto o del sector admitido. | Una vez |

### Enemigos y ritmo de partida

`EnemySpawner` lleva el tiempo activo que muestra el HUD. Prueba posiciones alrededor del jugador con espacio libre y una ruta completa por el NavMesh del agente. Retirar un enemigo vivo por distancia horizontal libera su cupo sin emitir `EnemyHealth.Died` ni conceder puntos. No equivale a una baja atribuida al jugador. Cada grupo usa un tope propio y la aparición depende de encontrar una posición válida en el intento.

| Enemigo | Presión configurada en Waterfront | Cómo ataca |
| --- | --- | --- |
| Soldado | Desde el inicio. El tope sube de **1 a 15** y el intervalo baja de **5 a 1 s** en **10 min**. | Se coloca alrededor del jugador y alterna guardia, preparación, golpe y recuperación. Durante el golpe abre el collider del arma y baja el escudo. Romper el escudo lo deja expuesto. |
| Dron | A partir de **4:00**. Hasta **3** vivos. El intervalo baja de **20 a 8 s** durante los siguientes 4 min. | Se desplaza con el agente y orbita. Su cuerpo flota a una altura que depende de la escala del jugador. El disparo hace un raycast y el `LineRenderer` muestra el trazador. Salta y usa los ligeros para alcanzarlo. |
| Tanque | A partir de **6:00**. Hasta **2** vivos. El intervalo baja de **30 a 14 s** durante los siguientes 4 min. | Se detiene en alcance, encara, carga y fija un destino al disparar. El proyectil viaja en arco y explota allí. Salir de la zona antes del impacto esquiva el daño. La explosión también rompe objetos simples. |

| Script | Función y puntos de entrada |
| --- | --- |
| [EnemySpawner.cs](Assets/Soteria/Scripts/Enemies/EnemySpawner.cs) | Controla `ElapsedTime` y los cupos por tipo. `TrySpawnEnemy` y `TrySpawnPrefab` validan ruta y espacio, asignan objetivos y registran bajas con `Died`. |
| [EnemyChase.cs](Assets/Soteria/Scripts/Enemies/EnemyChase.cs) | Lleva al soldado hacia el jugador. `ChooseApproachSlot` reparte posiciones y aplica separación entre agentes. Respeta las fases de ataque y empuje. |
| [EnemyAttack.cs](Assets/Soteria/Scripts/Enemies/EnemyAttack.cs) | Ejecuta la máquina de estados del soldado. `TryBeginAttack` valida distancia y espera, `SetPhase` gobierna la hitbox y `TryDamageTarget` aplica el golpe. |
| [EnemyAttackHitbox.cs](Assets/Soteria/Scripts/Enemies/EnemyAttackHitbox.cs) | Recibe contacto del arma y lo reenvía a `EnemyAttack`. |
| [EnemyShield.cs](Assets/Soteria/Scripts/Enemies/EnemyShield.cs) | `TryAbsorb` mantiene la resistencia del escudo, devuelve el resultado del bloqueo y oculta el equipo al romperse. Sincroniza la posición del escudo con la fase. |
| [EnemyHealth.cs](Assets/Soteria/Scripts/Enemies/EnemyHealth.cs) | `TakeDamage` consulta el escudo para daño directo, actualiza vida y dirige las reacciones. `Die` detiene la lógica enemiga, emite `Died` y activa la salida visual del tipo de enemigo. |
| [EnemyKnockback.cs](Assets/Soteria/Scripts/Enemies/EnemyKnockback.cs) | `Apply` desplaza al agente según tipo, dirección y multiplicador de golpe. El dash puede apartar a un soldado protegido. |
| [EnemyAnimation.cs](Assets/Soteria/Scripts/Enemies/EnemyAnimation.cs) | Sincroniza locomoción y fases del soldado con su Animator. `PlayAttack`, `PlayImpact` y `PlayDeath` controlan las variantes y reacciones. |
| [DroneFollow.cs](Assets/Soteria/Scripts/Enemies/DroneFollow.cs) | `SetTarget` enlaza al jugador. Usa NavMesh para acercarse, da paso a la órbita y orienta el dron al objetivo. |
| [DroneBody.cs](Assets/Soteria/Scripts/Enemies/DroneBody.cs) | Calcula altura y espacio de vuelo, anima el cuerpo, reproduce el zumbido y gestiona caída y desvanecimiento. |
| [DroneShooter.cs](Assets/Soteria/Scripts/Enemies/DroneShooter.cs) | `FireShot` resuelve el impacto mediante raycast durante la órbita. `DrawBullet` representa visualmente la trayectoria. |
| [TankAttack.cs](Assets/Soteria/Scripts/Enemies/TankAttack.cs) | Navega, carga, dispara y detona. `FireProjectile` fija el destino y `Detonate` llama a `AreaDamage.Apply`. |
| [EnemyBurn.cs](Assets/Soteria/Scripts/Enemies/EnemyBurn.cs) | `Ignite` administra duración, partículas y origen de la quemadura. Aplica daño cada 0,5 s a través del ataque de la quimera. |

### Destrucción del entorno

Los objetos pequeños usan sustitución de prefab. Al agotarse la vida, se desactivan su visual y sus colliders y se instancia la versión fracturada con el mismo montaje. Los fragmentos reaccionan al empuje y a la gravedad antes de desaparecer.

Los edificios preparados guardan sectores con vida propia. En **nivel 10**, `PreloadNearbyFractures` comienza a cargar datos en un radio de **60 m** desde `Resources` y los comparte por diseño. A partir del **nivel 11**, el primer golpe válido activa la lógica de sectores y asocia el impacto con uno de ellos. Cuando la cantidad de sectores rotos alcanza el porcentaje del prefab redondeado hacia arriba, se liberan los restantes de abajo hacia arriba y se deshabilita el obstáculo de navegación. Las cartas de rotura directa respetan el nivel mínimo y afectan al sector alcanzado.

| Script | Función y puntos de entrada |
| --- | --- |
| [IDestructible.cs](Assets/Soteria/Scripts/Destruction/IDestructible.cs) | Extiende `IDamageable` para reconocer los objetos y edificios a los que se aplican mejoras de destrucción. |
| [DestructibleObject.cs](Assets/Soteria/Scripts/Destruction/DestructibleObject.cs) | `TakeDamage` reduce vida, sustituye el objeto intacto por el prefab fracturado y devuelve la rotura en el resultado. |
| [FracturedDebris.cs](Assets/Soteria/Scripts/Destruction/FracturedDebris.cs) | `Release` activa la física de las piezas, aplica impulsos y coordina retirada y desvanecimiento. |
| [BuildingDestruction.cs](Assets/Soteria/Scripts/Destruction/BuildingDestruction.cs) | `AcceptsHitFrom`, `TakeDamage` y `ActivateSectors` resuelven qué sector recibe daño. `CollapseBuilding` libera los sectores por altura, retira el obstáculo y activa la curación por derrumbe si está desbloqueada. |
| [BuildingFractureData.cs](Assets/Soteria/Scripts/Destruction/BuildingFractureData.cs) | `ScriptableObject` que referencia las fracturas preparadas de cada diseño en [Resources/BuildingDestruction](Assets/Soteria/Resources/BuildingDestruction). |

### HUD, menús, feedback y audio

Al morir, `PlayerHealth` detiene el control y emite `Died`. `PauseDeathMenu` detiene la partida y reutiliza el panel de pausa para mostrar Game Over. Reiniciar carga Waterfront y Salir vuelve al inicio. La interferencia visual usa tiempo real y puede avanzar con la simulación detenida.

El sonido de ataque se dispara al inicio o por eventos del clip. El sonido de impacto usa el resultado del golpe. El servicio de audio selecciona variantes por identificador, reutiliza emisores y cambia de pista con la escena. Los pasos vienen de eventos en los clips de locomoción y `DroneBody` posee el emisor del zumbido. Los clips, volúmenes y variantes se editan en [Resources/AudioManager.prefab](Assets/Soteria/Resources/AudioManager.prefab).

| Script | Función y puntos de entrada |
| --- | --- |
| [ChimericTitleScreen.cs](Assets/Soteria/Scripts/UI/ChimericTitleScreen.cs) | Gestiona la secuencia de arranque del título. `StartGame` carga Waterfront y `QuitGame` sale del ejecutable. |
| [PauseDeathMenu.cs](Assets/Soteria/Scripts/UI/PauseDeathMenu.cs) | Escucha Escape y `Died`, administra tiempo y cursor y activa la interferencia de Game Over. `ResumeOrRestart` distingue reanudar de recargar y `Quit` vuelve al título. |
| [WaterfrontHUD.cs](Assets/Soteria/Scripts/UI/WaterfrontHUD.cs) | Formatea el reloj de `EnemySpawner` y dibuja los estados y recargas de Q, R y E. |
| [PlayerHealthBar.cs](Assets/Soteria/Scripts/UI/PlayerHealthBar.cs) | Dibuja vida actual y máxima con `HealthChanged` y anima el borde con `DamageTaken`. |
| [StaminaUI.cs](Assets/Soteria/Scripts/UI/StaminaUI.cs) | Dibuja la reserva y el aumento de capacidad con `StaminaChanged`. |
| [HudStatRow.cs](Assets/Soteria/Scripts/UI/HudStatRow.cs) | `Refresh` escribe el valor actual/máximo y ajusta el ancho de la fila a su barra. |
| [HudPlate.cs](Assets/Soteria/Scripts/UI/HudPlate.cs) | Dibuja la malla del fondo, borde y esquinas de paneles y botones de UI. |
| [PlayerFeedback.cs](Assets/Soteria/Scripts/Feedback/PlayerFeedback.cs) | Escucha impactos, daño recibido y aterrizajes. Coordina partículas, hit-stop y señales para la cámara. |
| [CameraImpactFeedback.cs](Assets/Soteria/Scripts/Feedback/CameraImpactFeedback.cs) | `PlayImpulse` manda un impulso de Cinemachine desde Main Camera hacia `CM_Chimera`. Un aterrizaje fuerte también puede usarlo. |
| [PlayerVisualFeedback.cs](Assets/Soteria/Scripts/Feedback/PlayerVisualFeedback.cs) | Aplica reacciones visuales transitorias al atacar, recibir daño o aterrizar. `CancelFeedback` restaura las transformaciones visuales. |
| [ObjectHitFeedback.cs](Assets/Soteria/Scripts/Feedback/ObjectHitFeedback.cs) | `PlayHit` anima la reacción del objeto y su destello. Restaura materiales y cancela tweens al deshabilitarse. |
| [ImpactEffectPool.cs](Assets/Soteria/Scripts/Feedback/ImpactEffectPool.cs) | `Play` reutiliza emisores de partículas de impacto. |
| [ImpactKind.cs](Assets/Soteria/Scripts/Feedback/ImpactKind.cs) | Enumera tipos de impacto para seleccionar su presentación. |
| [RendererFade.cs](Assets/Soteria/Scripts/Rendering/RendererFade.cs) | `Play` prepara materiales y desvanece los renderers antes de retirarlos. |
| [ComicOutline.cs](Assets/Soteria/Scripts/Rendering/ComicOutline.cs) | `OnRenderImage` aplica el contorno de estilo cómic en Built-in. |
| [AudioManager.cs](Assets/Soteria/Scripts/Audio/AudioManager.cs) | Carga un servicio persistente al arrancar. `PlaySfx` reproduce un evento, `PlayLoop` configura un emisor continuo y el cambio de escena selecciona la música. |
| [PlaySfx.cs](Assets/Soteria/Scripts/Audio/PlaySfx.cs) | Adaptador para que un UnityEvent del Inspector reproduzca un sonido por identificador. |

Los shaders de [Assets/Soteria/Shaders](Assets/Soteria/Shaders) cubren el sombreado cel (`CelLit`), el desvanecimiento de escombros (`CelLitDebrisFade`), los contornos (`ComicOutline`), la interferencia de Game Over (`EntityInterference`) y la superposición de la cámara de seguridad (`SecurityCameraOverlay`).

## Recorrido de verificación

**Recorrido corto.** Entra a Waterfront desde el título, rompe un objeto pequeño y comprueba el cambio de puntos en el HUD. La aparición de refuerzos, las habilidades obtenidas al azar y el derrumbe son comprobaciones adicionales: los grupos se habilitan por minutos de juego activo; las habilidades requieren elegir sus cartas; los edificios preparados aceptan daño a partir del nivel 11, aunque sus recursos empiecen a precargarse al 10. La tabla indica comportamientos que se pueden comprobar, no resultados de pruebas realizadas sobre un ejecutable concreto.

| Prueba en Play | Dónde seguir la ejecución |
| --- | --- |
| Inicia desde el título, pausa, reanuda y vuelve al inicio. Después comprueba Game Over y reinicio. | Orden de escenas, `ChimericTitleScreen`, `PauseDeathMenu` y evento `PlayerHealth.Died`. |
| Gasta estamina con sprint y dash. Prueba los dos combos, el remate y el ataque aéreo. | Acciones del mapa `Player`, reserva en `PlayerStamina`, tiempos y eventos de clips en `PlayerAttack`. |
| Rompe un objeto y derrota a un soldado. Sube de nivel y elige una carta. | `DamageResult`, `PlayerDestructionPoints.AddPoints` y `UpgradeMenu.ChooseUpgrade`. El reloj se detiene al elegir. |
| Espera los refuerzos, ataca a un dron en el aire y esquiva el proyectil de un tanque. | `EnemySpawner`, `DroneFollow`, `DroneShooter` y `TankAttack`. Los minutos señalan el primer intento. |
| Cuando salgan sus cartas, activa Q y R y observa la recarga. | `PlayerShield`, `PlayerCrystalBurst` y `WaterfrontHUD`. |
| Daña un edificio preparado en nivel 11 y sigue las roturas hasta el derrumbe. | `BuildingDestruction`, su umbral de sectores y su `NavMeshObstacle`. La curación por destrucción se aplica al completar la secuencia si está desbloqueada. |
| Cae al agua y observa el regreso al mapa. | Collider del agua, comprobación de suelo seco y `PlayerWaterRecovery`. |

Para registrar una sesión del ejecutable, puedes lanzarlo desde el **Símbolo del sistema** con `-logFile`, el nombre del binario de tu paquete y una ruta de registro distinta para cada sesión, para no confundir pruebas. En el log, `Ganaste` identifica el premio y `Subiste al nivel` registra el nuevo umbral.

```bat
"Chimeric.exe" -logFile "%TEMP%\Chimeric-evaluacion.log"
```

## Recursos y créditos

- **Entorno.** Soteria Waterfront combina geometría preparada en Blender con [City Kit Commercial, Industrial, Roads, Car Kit y Survival Kit de Kenney](Assets/ThirdParty/Kenney). Los avisos CC0 están junto a cada pack. Los objetos y edificios preparados se fracturaron con Blender y Cell Fracture.
- **Personajes y animación.** El modelo y el texturizado de la quimera se encargaron a una artista 3D. El rig y la preparación de las animaciones se trabajaron en Blender con captura de movimiento de Rokoko Vision. Los enemigos del MVP usan modelos de Tripo3D y el soldado integra clips de Mixamo.
- **Sonido y efectos.** Música de Isabel Cruzat, efectos generados con ElevenLabs, animación de efectos con DOTween y recursos de Hovl Studio Magic Effects y VFX Fire Package. El audio del juego está en [Assets/Soteria/Audio](Assets/Soteria/Audio).
- **Desarrollo.** Lucas Morales Guzmán. Se usó Codex como apoyo en programación, diagnóstico e integración de recursos durante el desarrollo del MVP.

La revisión se distribuye como proyecto Unity con `Assets`, `Packages` y `ProjectSettings`. El recorrido jugable consiste en iniciar, sobrevivir, progresar y reiniciar o volver al título tras la derrota.
