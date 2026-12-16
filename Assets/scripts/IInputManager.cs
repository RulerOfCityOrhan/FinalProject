using UnityEngine;

namespace FinalProject.Player
{
    public interface IInputManager
    {
        Vector2 moveInput { get; }
        Vector2 lookInput { get; }
        bool jump { get; }
        bool sprint { get; }
        bool crouch { get; }
        bool slide { get; }

        // Otomatik koşu açıksa true: karakter kendiliğinden ileri gider.
        bool autoRun { get; }

        // Bekleyen dash isteği: -1 = sola, +1 = sağa, 0 = yok.
        // Tek seferlik bir olaydır; dash başladığında ConsumeDash() ile temizlenmelidir.
        int dashRequest { get; }
        void ConsumeDash();
    }
}
