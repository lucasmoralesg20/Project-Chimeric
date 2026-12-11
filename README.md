# Project Chimeric

Prototipo de acción en tercera persona para Windows. Controlas una quimera en Soteria Waterfront, una isla urbana con objetos destructibles y enemigos que persiguen al jugador.

## Abrir el proyecto

Usa **Unity 6000.3.6f1** con soporte para Windows y **Git LFS**.

```sh
git lfs install
git clone https://github.com/lucasmoralesg20/Project-Chimeric.git
cd Project-Chimeric
git lfs pull
```

Añade la carpeta a Unity Hub y abre [SoteriaWaterfront](Assets/Soteria/Scenes/SoteriaWaterfront.unity). Unity resuelve las dependencias de `Packages/manifest.json`. El proyecto usa Built-in Render Pipeline, Input System y AI Navigation.

## Cómo se conectan los sistemas

El código del juego está en [`Assets/Soteria/Scripts`](Assets/Soteria/Scripts). Los prefabs declaran los componentes y la escena los conecta con el terreno, el HUD y la aparición de enemigos.

| Sistema | Flujo técnico |
| --- | --- |
| Movimiento y cámara | `PlayerMovement` interpreta el movimiento en relación con `ThirdPersonCamera` y usa el Rigidbody del personaje. `PlayerStamina` gestiona el gasto y la recuperación. `PlayerAnimation` y `PlayerRootMotion` conectan desplazamiento y animación. |
| Combate | `PlayerAttack` abre las ventanas de impacto de las manos. `AttackHitbox` transmite el contacto a un receptor `IDamageable`, que devuelve un `DamageResult`. Dos colliders del mismo receptor no cuentan como dos impactos en una misma ventana. |
| Destrucción | Cuando se rompe un objeto, `DestructibleObject` desactiva su representación y sus colliders originales y crea el reemplazo fracturado. `FracturedDebris` gestiona los restos. |
| Enemigos | `EnemySpawner` regula los intentos de aparición y el límite de enemigos vivos con el tiempo. Comprueba espacio libre y una ruta válida de NavMesh. `EnemyChase` acerca el enemigo; `EnemyAttack` separa preparación, golpe y recuperación. `EnemyShield` absorbe daño mientras está arriba. |
| Feedback y reinicio | `PlayerHealth` y `PlayerStamina` exponen los valores al HUD. Los componentes de feedback reaccionan al contacto; `PlayerHealth` recarga la escena al morir. |

## Qué revisar en el Inspector

- **Jugador:** acciones de entrada, Rigidbody, capas de suelo y daño, colliders de las manos y referencias del Animator.
- **Enemigo:** agente NavMesh, collider de ataque, escudo y referencias para la persecución.
- **Waterfront:** superficie de navegación, prefab del spawner y enlaces del HUD.

El juego usa archivos `.meta` para mantener las referencias entre escenas, prefabs y recursos. Las cachés, builds y ajustes locales no forman parte del código fuente. Consulta los avisos de licencia junto a los recursos de terceros, incluido Kenney en `Assets/ThirdParty/Kenney`.
