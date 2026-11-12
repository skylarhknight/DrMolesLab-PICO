using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // The station origin is on its work surface, facing in the same direction as the researcher.
    // The performance owner samples bones first, then calls Sample on this component.
    public sealed class ResearcherStationProps : MonoBehaviour
    {
        [Serializable] struct ParkedProp
        {
            public Transform model;
            public Vector3 position;
            public Quaternion rotation;

            public ParkedProp(Transform model)
            {
                this.model = model;
                position = model ? model.localPosition : Vector3.zero;
                rotation = model ? model.localRotation : Quaternion.identity;
            }

            public void Pose(Vector3 destination, Quaternion angle, float reach, float lift = 0)
            {
                if (!model) return;
                if (reach <= 0) { Park(); return; }
                var p = Vector3.Lerp(position, destination, reach);
                p.y += 4f * lift * reach * (1f - reach);
                model.SetLocalPositionAndRotation(p, Quaternion.Slerp(rotation, angle, reach));
            }

            public void Park()
            {
                if (model && (model.localPosition != position || model.localRotation != rotation))
                    model.SetLocalPositionAndRotation(position, rotation);
            }
        }

        [SerializeField] string stationId;
        [SerializeField] Transform leftTip, rightTip;
        [SerializeField] ParkedProp instrument, sample;
        [SerializeField] Vector3 workingPoint;
        [SerializeField] Transform foam, crown, spill;

        public string StationId => stationId;
        public Transform EventVisual => stationId == "C01" ? sample.model : foam;
        public bool EventVisible { get; private set; }
        public bool HasBindings => leftTip && rightTip && instrument.model &&
            ((stationId == "C01" || stationId == "C02") ? sample.model != null
                : stationId == "C03" && foam && crown && spill && crown.parent == foam && spill.parent == foam);

        public void Configure(string id, Transform left, Transform right, Transform tool, Transform specimen,
            Vector3 workPoint, Transform foamRoot, Transform foamCrown, Transform foamSpill)
        {
            stationId = id;
            leftTip = left; rightTip = right;
            instrument = new ParkedProp(tool); sample = new ParkedProp(specimen);
            workingPoint = workPoint;
            foam = foamRoot; crown = foamCrown; spill = foamSpill;
            Sample("WorkingRest", 0);
        }

        public void Sample(string clipName, float normalizedPhase)
        {
            float t = Mathf.Clamp01(normalizedPhase);
            EventVisible = false;
            if (foam && clipName != "HedgehogFoam" && foam.gameObject.activeSelf) foam.gameObject.SetActive(false);

            if (stationId == "C01" && clipName == "RaccoonCatch")
            {
                instrument.Park();
                CatchFlask(t);
                return;
            }
            if (stationId == "C02" && clipName == "RabbitShake")
            {
                instrument.Park();
                ShakeTube(t);
                return;
            }

            sample.Park();
            if (stationId == "C01" && clipName == "RaccoonRecord")
                Write(t);
            else if (stationId == "C02" && clipName == "RabbitPipette")
                Pipette(t);
            else if (stationId == "C03" && clipName == "HedgehogStir")
                Stir(t);
            else
                instrument.Park();
            if (stationId == "C03" && clipName == "HedgehogFoam") Overflow(t);
        }

        void Write(float t)
        {
            float held = Envelope(t, .09f, .30f, .70f, .91f);
            var grip = transform.InverseTransformPoint(leftTip.position);
            // A short writing stroke stays on the open page as the hand moves.
            var tip = new Vector3(Mathf.Clamp(grip.x - .012f, workingPoint.x - .077f, workingPoint.x + .077f),
                workingPoint.y, Mathf.Clamp(grip.z + .025f, workingPoint.z - .045f, workingPoint.z + .045f));
            var direction = grip - tip;
            instrument.Pose(tip, PointUp(direction), held, .018f);
        }

        void Pipette(float t)
        {
            float held = Envelope(t, .08f, .30f, .70f, .91f);
            var grip = transform.InverseTransformPoint(rightTip.position);
            // The slim tapered end enters the empty beaker. The thumb plunger remains above the rim.
            var direction = (grip - workingPoint).normalized;
            var rotation = PointUp(direction);
            var tip = grip - direction * .105f;
            float immersed = Envelope(t, .33f, .45f, .69f, .76f);
            tip.y = Mathf.Max(Mathf.Lerp(workingPoint.y + .037f, .009f, immersed), tip.y);
            instrument.Pose(tip, rotation, held, .065f);
        }

        void ShakeTube(float t)
        {
            float lift = Envelope(t, .095f, .245f, .81f, .91f);
            if (lift == 0) { sample.Park(); return; }
            var dock = sample.position + Vector3.up * (.074f * lift);
            float carry = Envelope(t, .245f, .34f, .72f, .81f);
            var rotation = Quaternion.Inverse(transform.rotation) * rightTip.rotation;
            var grip = transform.InverseTransformPoint(rightTip.position);
            var held = grip - rotation * Vector3.up * .0532f;
            var point = Vector3.Lerp(dock, held, carry);
            // Leave the 91mm rack vertically before tipping the sealed sample.
            point.y += .025f * 4 * carry * (1 - carry);
            sample.model.SetLocalPositionAndRotation(point, Quaternion.Slerp(sample.rotation, rotation, carry));
        }

        void Stir(float t)
        {
            float held = Envelope(t, .08f, .30f, .72f, .91f);
            var grip = transform.InverseTransformPoint(rightTip.position);
            // Keep the immersed end within the flask's open neck, with a small stirring circle.
            float theta = 11f * Mathf.PI * t;
            var rim = workingPoint + new Vector3(Mathf.Cos(theta) * .0018f, 0, Mathf.Sin(theta) * .0018f);
            var direction = Vector3.RotateTowards(Vector3.up, (grip - rim).normalized, .075f, 0);
            float immersed = Envelope(t, .27f, .34f, .69f, .77f);
            instrument.Pose(rim + direction * Mathf.Lerp(.038f, -.032f, immersed), PointUp(direction), held, .043f);
        }

        void CatchFlask(float t)
        {
            if (t <= .23f || t >= .89f) { sample.Park(); return; }
            var home = sample.position;
            float lift = Smooth(.23f, .51f, t);
            float grip = Smooth(.51f, .595f, t);
            var airborne = home + new Vector3(.025f * Mathf.Sin(t * 13f), .188f, .018f) * lift;
            var between = transform.InverseTransformPoint((leftTip.position + rightTip.position) * .5f);
            var caught = between - Vector3.up * .097f;
            caught.y = Mathf.Max(home.y, caught.y);
            float landing = Smooth(.69f, .86f, t);
            var position = Vector3.Lerp(Vector3.Lerp(airborne, caught, grip), home, landing);
            var angle = sample.rotation * Quaternion.Euler(0, 20f * lift * (1f - landing), 9f * lift * (1f - grip));
            sample.model.SetLocalPositionAndRotation(position, angle);
            EventVisible = position.y > home.y + .012f;
        }

        void Overflow(float t)
        {
            float head = Envelope(t, .20f, .46f, .75f, .91f);
            float flow = Envelope(t, .38f, .65f, .77f, .90f);
            EventVisible = head > .002f;
            if (foam.gameObject.activeSelf != EventVisible) foam.gameObject.SetActive(EventVisible);
            if (!EventVisible) return;
            float breath = 1f + .045f * Mathf.Sin(38f * t);
            crown.localScale = new Vector3(head * breath, head, head * breath);
            spill.localScale = new Vector3(flow, flow, flow);
        }

        static Quaternion PointUp(Vector3 direction) => direction.sqrMagnitude > .000001f
            ? Quaternion.FromToRotation(Vector3.up, direction.normalized) : Quaternion.identity;
        static float Smooth(float start, float end, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
        static float Envelope(float t, float start, float full, float release, float end) =>
            Smooth(start, full, t) * (1f - Smooth(release, end, t));
    }
}
