using UnityEngine;

namespace DeskWreck
{
    /// <summary>
    /// A piece that counts toward the level's "wreck" score once it has been knocked
    /// far enough from where it started.
    /// </summary>
    public class TargetPiece : MonoBehaviour
    {
        public float moveThreshold = 0.03f;   // metres
        public float angleThreshold = 35f;    // degrees

        Vector3 startPos;
        Quaternion startRot;

        public Rigidbody Body { get; private set; }

        public void Init()
        {
            Body = GetComponent<Rigidbody>();
            startPos = transform.position;
            startRot = transform.rotation;
        }

        public bool IsWrecked =>
            (transform.position - startPos).sqrMagnitude > moveThreshold * moveThreshold ||
            Quaternion.Angle(transform.rotation, startRot) > angleThreshold;
    }
}
