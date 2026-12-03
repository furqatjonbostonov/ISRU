using UnityEngine;
using MarsOutpost.Core;

namespace MarsOutpost.World3D
{
    [RequireComponent(typeof(Collider))]
    public class ModuleInteractable : MonoBehaviour
    {
        public ModuleType moduleType;
        public OutpostModuleVisual visual;
        public Transform interactionSpot;

        public Vector3 GetApproachPoint()
        {
            return interactionSpot != null ? interactionSpot.position : transform.position;
        }
    }
}
