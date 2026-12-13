using UnityEngine;

namespace TeamDefence.PlayerWeapons
{
    /// <summary>
    /// Non-lethal taser weapon used by players to arrest suspects.
    /// Delegates arrest/penalty arbitration exclusively to <see cref="NPCJudgmentManager"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "TaserWeaponData", menuName = PlayerWeaponConstants.MenuRoot + "Taser Gun")]
    public class TaserWeaponSO : RaycastPlayerWeaponSO
    {
        [Header("Taser Electric Arc")]
        [SerializeField, Range(2, 16)] private int arcSegmentCount = 8;

        [SerializeField, Min(0f)] private float arcJitterAmplitude = 0.045f;

        [SerializeField, Min(0.02f)] private float arcDisplayDuration = 0.12f;

        public override float VisualEffectDuration => arcDisplayDuration;

        protected override void OnHitTarget(PlayerWeaponContext context, RaycastHit hit)
        {
            if (hit.collider == null)
            {
                return;
            }

            NPCBase npc = hit.collider.GetComponentInParent<NPCBase>();
            if (npc == null)
            {
                return;
            }

            NPCJudgmentManager.Instance?.ReportTaserHit(npc, context.OwnerClientId);
        }

        public override void ExecuteVisualFeedback(PlayerWeaponContext context, Vector3 origin, Vector3 endPoint, bool didHit)
        {
            LineRenderer line = context?.EffectLine;
            if (line == null)
            {
                return;
            }

            int segments = Mathf.Max(2, arcSegmentCount);
            line.positionCount = segments + 1;
            line.SetPosition(0, origin);
            line.SetPosition(segments, endPoint);

            BuildJitteredArcPoints(line, origin, endPoint, segments);
            line.enabled = true;
        }

        private void BuildJitteredArcPoints(LineRenderer line, Vector3 origin, Vector3 endPoint, int segments)
        {
            Vector3 span = endPoint - origin;
            Vector3 forward = span.sqrMagnitude > 0.0001f ? span.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(forward, Vector3.up);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.Cross(forward, Vector3.right);
            }
            right.Normalize();
            Vector3 up = Vector3.Cross(right, forward).normalized;

            for (int i = 1; i < segments; i++)
            {
                float t = (float)i / segments;
                Vector3 basePoint = Vector3.Lerp(origin, endPoint, t);
                Vector2 offset = Random.insideUnitCircle * arcJitterAmplitude;
                line.SetPosition(i, basePoint + right * offset.x + up * offset.y);
            }
        }
    }
}

