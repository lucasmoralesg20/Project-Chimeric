// Lista de tipos de impacto que PlayerFeedback envia a ImpactEffectPool.
// No ejecuta funciones: permite elegir que particulas y sonido corresponden.
public enum ImpactKind
{
    // Golpe aceptado sin destruir al objetivo, incluido un bloqueo del escudo.
    Hit,
    // Golpe que destruye el objeto o termina con la vida del enemigo.
    Break,
    // Contacto con el suelo tras una caida que supera los filtros de aterrizaje.
    Landing,
    // Golpe que descuenta vida a la quimera.
    DamageTaken
}
