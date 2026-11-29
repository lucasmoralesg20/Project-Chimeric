// Es el acuerdo comun para cualquier objeto que pueda recibir daño.
// No aplica daño por si mismo: jugador, enemigo y objetos destructibles
// implementan su propia version de TakeDamage, pero el atacante los llama igual.
public interface IDamageable
{
    // Recibe los datos del golpe y devuelve lo que el objetivo realmente acepto.
    // El resultado permite al atacante distinguir un impacto valido de uno rechazado.
    DamageResult TakeDamage(DamageInfo damage);
}
