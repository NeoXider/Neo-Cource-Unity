using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lessons.M6.Y4
{
    public class ShooterController : MonoBehaviour
    {
        public static ShooterController instance;

        private int score;

        // Запоминаем себя, как только объект появился
        void Awake()
        {
            instance = this;
        }

        // Вызывается один раз при старте сцены
        void Start()
        {
            // После перезапуска время снова идёт
            Time.timeScale = 1f;
            ShooterUI.instance.ShowScore(score);
        }

        // Начисляет очки за сбитого врага
        public void AddScore(int points)
        {
            score += points;
            ShooterUI.instance.ShowScore(score);
        }

        // Проигрыш: обновляем рекорд, показываем итог и останавливаем время
        public void GameOver()
        {
            // Достаём сохранённый рекорд (0, если его ещё нет)
            int bestScore = PlayerPrefs.GetInt("BestScore", 0);

            // Побили рекорд — записываем новый
            if (score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt("BestScore", bestScore);
            }

            ShooterUI.instance.ShowGameOver(score, bestScore);
            Time.timeScale = 0f;
        }

        // Перезапускает сцену: игра начинается заново
        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
