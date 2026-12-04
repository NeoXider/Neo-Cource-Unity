using UnityEngine;

namespace Lessons.M6.Y4
{
    public class Bomb : MovingObject
    {
        public int damage = 100;

        // Вызывается, когда бомба коснулась другого коллайдера
        void OnTriggerEnter2D(Collider2D other)
        {
            PlayerShooter shooter = other.GetComponent<PlayerShooter>();

            // Бомбу подбирает только корабль игрока
            if (shooter == null)
            {
                return;
            }

            // Наносим урон каждому врагу
            Enemy[] enemies = FindObjectsByType<Enemy>();
            foreach (Enemy enemy in enemies)
            {
                enemy.TakeDamage(damage);
            }

            Destroy(gameObject);
        }
    }
}
