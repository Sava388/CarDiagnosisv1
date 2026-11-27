using UnityEngine;

namespace Diagnoz
{
    // Mark II: открываемые части машины. Капот открывает WorkshopDirector при входе в осмотр и закрывает при выходе.
    // В сцене со старой машиной этого компонента нет, и вызовы ничего не делают.
    [DisallowMultipleComponent]
    public sealed class VehicleRig : MonoBehaviour
    {
        [SerializeField] private CarOpenable hood;
        [SerializeField] private CarOpenable[] openables = new CarOpenable[0];

        public CarOpenable Hood => hood;

        public void Configure(CarOpenable hoodPart, CarOpenable[] all) { hood = hoodPart; openables = all ?? new CarOpenable[0]; }

        public void SetHoodOpen(bool open) { if (hood != null) hood.SetOpen(open); }

        public void CloseAll(bool instant)
        {
            if (openables == null) return;
            foreach (CarOpenable o in openables) if (o != null) o.SetOpen(false, instant);
        }
    }
}
