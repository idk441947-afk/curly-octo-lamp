using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using XRDeviceInput = UnityEngine.XR.InputDevice;
using Usage = UnityEngine.XR.CommonUsages;

namespace Mines
{
    // The feet collider moves independently of the tracking-space poses. In VR there is
    // no synthetic forward vector: the only propulsion is contact, release or room motion.
    public sealed class Rig
    {
        public readonly Camera cam;
        public readonly Transform head;
        public readonly Hand left, right;
        public readonly Hand[] hands;
        public bool Desktop { get; private set; }
        public bool UsesHands => left.optical || right.optical;
        public Vector3 Feet => capsule.transform.position;
        public Vector3 Backpack => head.position - flat * .31f - Vector3.up * .292f;

        readonly Game g;
        readonly CharacterController capsule;
        readonly Avatar player;
        readonly Mirror mirror;
        readonly List<XRHandSubsystem> skeletons = new List<XRHandSubsystem>();
        XRHandSubsystem skeleton;
        XRDeviceInput headset;
        Quaternion tracking = Quaternion.identity, view = Quaternion.identity;
        Vector3 flat = Vector3.forward, lastEye, trackingEye, eye, velocity, takeoff;
        float baseEye, height, scanAt, stepTime, yaw, pitch;
        bool resetPose = true, touching, onFloor, beforeRender, swing;
        const float Radius = .076f;
        const int Surfaces = 1 << 0;
        static readonly Vector3 Up = Vector3.up;

        public Rig(Game game)
        {
            g = game;
            Transform root = Art.Group(g.transform, "Tracking space", Vector3.zero);
            Transform pivot = Art.Group(root, "Body", Vector3.zero);
            pivot.gameObject.layer = 2;
            capsule = pivot.gameObject.AddComponent<CharacterController>();
            capsule.radius = .175f;
            capsule.height = 1.12f;
            capsule.center = Up * .56f;
            capsule.stepOffset = .149f;
            capsule.skinWidth = .018f;
            capsule.slopeLimit = 51;
            capsule.minMoveDistance = 0;
            head = Art.Group(root, "Center eye", Vector3.zero);
            head.gameObject.tag = "MainCamera";
            cam = head.gameObject.AddComponent<Camera>();
            cam.nearClipPlane = .043f;
            cam.farClipPlane = 56;
            cam.fieldOfView = 81;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            head.gameObject.AddComponent<AudioListener>();
            left = new Hand(root, true); right = new Hand(root, false);
            hands = new[] { left, right };
            player = new Avatar(root, true);
            mirror = new Mirror(g.world.mirror, root);
            Desktop = CanSimulate();
            if (Desktop) Capture(true);
            else XRDevice.DisableAutoXRCameraTracking(cam, true);
            Application.onBeforeRender += LateHead;
            Teleport(g.world.rooms[0].spawn);
        }

        static bool CanSimulate()
        {
            return Application.platform != RuntimePlatform.Android && !XRSettings.isDeviceActive;
        }

        public void Dispose()
        {
            Application.onBeforeRender -= LateHead;
            if (Desktop) Capture(false);
            player.Dispose();
            mirror.Dispose();
        }

        public void Teleport(Vector3 feet)
        {
            capsule.enabled = false;
            capsule.transform.position = feet + Up * .025f;
            capsule.enabled = true;
            yaw = pitch = 0;
            view = Quaternion.identity;
            flat = Vector3.forward;
            height = Desktop ? 1.36f : .97f;
            head.SetPositionAndRotation(Feet + Up * height, view);
            foreach (Hand h in hands)
            {
                h.support = null;
                h.velocity = Vector3.zero;
                h.palm.SetPositionAndRotation(head.position + Rest(h), view);
            }
            touching = swing = onFloor = beforeRender = false;
            takeoff = velocity = Vector3.zero;
            resetPose = true;
        }

        Vector3 Rest(Hand h) => new Vector3(h == left ? -.29f : .29f, -.39f, .31f);

        bool ReadEye(out Vector3 p, out Quaternion r)
        {
            p = default;
            r = Quaternion.identity;
            if (!headset.isValid) headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return headset.isValid &&
                   (!headset.TryGetFeatureValue(Usage.isTracked, out bool tracked) || tracked) &&
                   (headset.TryGetFeatureValue(Usage.centerEyePosition, out p) ||
                    headset.TryGetFeatureValue(Usage.devicePosition, out p)) &&
                   (headset.TryGetFeatureValue(Usage.centerEyeRotation, out r) ||
                    headset.TryGetFeatureValue(Usage.deviceRotation, out r)) && Quaternion.Dot(r, r) > .9f;
        }

        // A second pose sample right before rendering reduces HMD latency. Physics remains
        // on the regular frame and never advances from this callback.
        void LateHead()
        {
            if (!beforeRender || Desktop || !head || !ReadEye(out Vector3 position, out Quaternion rotation)) return;
            head.SetPositionAndRotation(eye + Vector3.ClampMagnitude(tracking * (position - trackingEye), .042f),
                                        tracking * rotation);
        }

        bool Track(float power)
        {
            if (!ReadEye(out trackingEye, out Quaternion orientation))
            {
                left.Buttons(false); right.Buttons(false);
                velocity = takeoff = Vector3.zero;
                touching = swing = false;
                resetPose = true;
                return false;
            }

            if (resetPose)
            {
                baseEye = trackingEye.y;
                // Face the route board at spawn independently of the user's playspace.
                tracking = Quaternion.Euler(0, -orientation.eulerAngles.y, 0);
                lastEye = trackingEye;
            }
            Vector3 roomStep = tracking * (trackingEye - lastEye);
            lastEye = trackingEye;
            roomStep.y = 0;
            if (roomStep.sqrMagnitude > .185f)
            {
                // A system recenter is a discontinuity, never a jump impulse.
                resetPose = true;
                return false;
            }
            if (roomStep.sqrMagnitude > 0) capsule.Move(roomStep);
            view = tracking * orientation;
            height = Mathf.Clamp(.97f + trackingEye.y - baseEye, .45f, 1.52f);
            UpdateFacing();
            if ((skeleton == null || !skeleton.running) && Time.unscaledTime >= scanAt)
            {
                scanAt = Time.unscaledTime + 1;
                SubsystemManager.GetSubsystems(skeletons);
                skeleton = null;
                foreach (XRHandSubsystem available in skeletons)
                    if (available.running) { skeleton = available; break; }
            }

            Quaternion body = Quaternion.LookRotation(flat, Up);
            // A short virtual body plus a small extension lets relaxed arms touch the
            // floor. Stretch the arm from the shoulder, never the headset translation.
            float gain = Mathf.Clamp(1.17f * Mathf.Sqrt(power), 1.04f, 1.64f);
            foreach (Hand h in hands)
            {
                h.Read(skeleton);
                if (!h.tracked)
                {
                    h.offset = body * Rest(h);
                    h.rotation = body;
                    continue;
                }
                h.rotation = tracking * h.sample.rotation;
                Vector3 shoulder = body * new Vector3(h == left ? -.19f : .19f, -.19f, 0);
                Vector3 reach = tracking * (h.sample.position - trackingEye) - shoulder;
                h.offset = shoulder + Vector3.ClampMagnitude(reach * gain, .99f * gain) - Up * .043f;
            }
            return true;
        }

        void UpdateFacing()
        {
            Vector3 forward = view * Vector3.forward;
            forward.y = 0;
            if (forward.sqrMagnitude > .005f) flat = forward.normalized;
        }

        void Resize()
        {
            const float crown = .145f;
            float old = capsule.height - crown;
            float rise = height - old;
            Vector3 center = Feet + Up * (capsule.height - capsule.radius);
            if (rise > .001f && Physics.SphereCast(center, capsule.radius - .01f, Up, out RaycastHit hit,
                                                   rise + .025f, Surfaces, QueryTriggerInteraction.Ignore))
                height = old + Mathf.Max(0, hit.distance - .024f);
            float total = height + crown;
            if (Mathf.Abs(capsule.height - total) < .001f) return;
            capsule.height = total;
            capsule.center = Up * (total * .5f);
        }

        // Stop just outside the surface. Begin the cast at the previous visible
        // palm, not at the new controller position, so fast sweeps cannot tunnel.
        static bool Sweep(Vector3 start, Vector3 end, out Vector3 stop, out RaycastHit hit)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            hit = default;
            stop = end;
            if (length < .0001f || !Physics.SphereCast(start, Radius, delta / length, out hit,
                                  length + .002f, Surfaces, QueryTriggerInteraction.Ignore)) return false;
            stop = start + (delta / length) * Mathf.Max(0, hit.distance - .003f);
            return true;
        }

        bool Contact(Hand h)
        {
            if (!h.tracked || h.fresh || resetPose || h.busy || (Desktop && !h.grip))
            {
                h.support = null;
                return false;
            }
            Vector3 target = eye + h.offset;
            if (h.support)
            {
                Vector3 gap = target - h.anchor;
                // Unclenched hands stick under compression only. A grip can pull.
                if (h.support.enabled && h.support.gameObject.activeInHierarchy &&
                    (h.grip || (!h.gripUp && Vector3.Dot(gap, h.normal) < .004f))
                    && (eye - h.anchor).sqrMagnitude < 3.8f) return true;
                h.support = null;
                return false;
            }
            Vector3 from = h.palm.position;
            if (!Sweep(from, target, out Vector3 stop, out RaycastHit hit)) return false;
            h.support = hit.collider;
            h.anchor = stop;
            h.normal = hit.normal;
            if ((target - from).sqrMagnitude > .00004f || h.gripDown) h.Buzz(.17f, .023f);
            return true;
        }

        void Move(float dt, float power, bool monster, Vector3 walk)
        {
            Vector3 start = Feet;
            eye = start + Up * height;
            int count = 0;
            Hand anchor = null;
            Vector3 pull = Vector3.zero;
            foreach (Hand h in hands)
            {
                if (!Contact(h)) continue;
                anchor = h;
                count++;
                pull += h.anchor - (eye + h.offset);
            }

            float limit = Mathf.Clamp(7.5f * power, 2, 19);
            Vector3 travel;
            bool pendulum = count == 1 && anchor.grip && anchor.normal.y < -.36f
                            && anchor.anchor.y > eye.y + .08f && !onFloor;
            if (count != 0)
            {
                if (pendulum)
                {
                    // Hanging by one hand under a branch or crossbeam. Integrate the
                    // tangent velocity, then enforce the actual reaching arm length.
                    Vector3 radius = eye - anchor.anchor;
                    Vector3 tangent = Vector3.ProjectOnPlane(velocity - Up * (12f * dt), radius);
                    Vector3 predicted = radius + tangent * dt - (anchor.offset - anchor.lastOffset);
                    travel = predicted.normalized * Mathf.Max(.15f, anchor.offset.magnitude) - radius;
                }
                else travel = pull / count;
                travel = Vector3.ClampMagnitude(travel, limit * dt);
            }
            else
            {
                if (touching)
                {
                    velocity = Vector3.ClampMagnitude(takeoff * (1.19f * power), limit);
                    if (velocity.y > 1.55f)
                        g.Sound(Cue.Jump, Feet, .45f);
                }
                if (Desktop)
                {
                    velocity.x = walk.x;
                    velocity.z = walk.z;
                    if (onFloor && walk.y > 0)
                    {
                        velocity.y = monster ? 9.2f : 5.95f;
                        g.Sound(Cue.Jump, Feet, .45f);
                    }
                }
                else
                {
                    float drag = Mathf.Exp(-(onFloor ? 5.9f : .21f) * dt);
                    velocity.x *= drag; velocity.z *= drag;
                }
                if (onFloor && velocity.y < .01f) velocity.y = -1.8f;
                velocity.y = Mathf.Max(-19f, velocity.y - 13.1f * dt);
                travel = velocity * dt;
            }

            CollisionFlags flags = capsule.Move(travel);
            Vector3 trueSpeed = (Feet - start) / dt;
            onFloor = (flags & CollisionFlags.Below) != 0;
            if (count > 0)
            {
                velocity = trueSpeed;
                float blend = !touching || pendulum != swing ? 1 : 1f - Mathf.Exp(-dt * 23f);
                takeoff = Vector3.Lerp(takeoff, trueSpeed, blend);
            }
            else
            {
                if ((flags & CollisionFlags.Above) != 0) velocity.y = Mathf.Min(velocity.y, 0);
                if ((flags & CollisionFlags.Sides) != 0)
                {
                    velocity.x = trueSpeed.x;
                    velocity.z = trueSpeed.z;
                }
            }
            if (onFloor && Time.time >= stepTime && (trueSpeed.x * trueSpeed.x + trueSpeed.z * trueSpeed.z) > 2)
            {
                stepTime = Time.time + .37f;
                g.Sound(Cue.Step, Feet, .28f);
            }
            touching = count != 0;
            swing = pendulum;
            eye = Feet + Up * height;
            head.SetPositionAndRotation(eye, view);
        }

        void PlaceHands(float dt)
        {
            foreach (Hand h in hands)
            {
                Vector3 old = h.palm.position;
                Vector3 target = eye + h.offset;
                bool changed = resetPose || h.fresh;
                if (h.support) target = h.anchor;
                else
                {
                    // Keep busy hands and newly acquired poses out of geometry too.
                    if (!changed && Sweep(old, target, out Vector3 stopped, out _)) target = stopped;
                    if (Sweep(eye, target, out Vector3 visible, out _)) target = visible;
                }
                h.velocity = !h.tracked || changed ? Vector3.zero :
                    Vector3.ClampMagnitude((target - old) / dt, 15);
                h.palm.SetPositionAndRotation(target, h.rotation);
                h.lastOffset = h.offset;
            }
        }

        public void Tick()
        {
            float dt = Mathf.Clamp(Time.deltaTime, .001f, .045f);
            beforeRender = false;
            bool desktop = CanSimulate();
            if (desktop != Desktop)
            {
                Desktop = desktop;
                Capture(Desktop);
                XRDevice.DisableAutoXRCameraTracking(cam, !Desktop);
                Teleport(Feet);
            }
            bool monster = g.wildlife.IsMonster;
            float power = Mathf.Clamp(g.speed, .4f, 3f) * (monster ? 1.6f : 1f);
            Vector3 walk = Vector3.zero;
            if (Desktop) walk = Simulate(dt, power);
            else if (!Track(power)) return;
            Resize();
            Move(dt, power, monster, walk);
            PlaceHands(dt);
            beforeRender = !Desktop;
            resetPose = false;
            bool hidden = g.wildlife.Invisible;
            bool lamp = g.p.flashlight && g.p.lightOn;
            if (player.Root.gameObject.activeSelf == hidden) player.Root.gameObject.SetActive(!hidden);
            player.Dress(Art.Fur(g.p.fur), g.p.hat, monster, lamp);
            player.Pose(eye, view, left.palm.position, left.palm.rotation, right.palm.position, right.palm.rotation,
                        left.grip || left.busy, right.grip || right.busy);
            mirror.Draw(this, g, monster, hidden);
        }

        static void Capture(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // Editor and desktop accessibility harness. None of this path runs on Android.
        Vector3 Simulate(float dt, float power)
        {
            Keyboard k = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool active = Cursor.lockState == CursorLockMode.Locked;
            if (k != null && k.escapeKey.wasPressedThisFrame) Capture(false);
            if (!active && mouse != null && mouse.leftButton.wasPressedThisFrame) Capture(true);
            if (active && mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                yaw += look.x * .116f;
                pitch = Mathf.Clamp(pitch - look.y * .116f, -85, 85);
            }
            view = Quaternion.Euler(pitch, yaw, 0);
            UpdateFacing();
            Vector3 walk = Vector3.zero;
            bool crouch = false;
            if (k != null && active && !g.ui.Open)
            {
                Vector2 move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                                           (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                crouch = k.cKey.isPressed;
                walk = Vector3.ClampMagnitude(flat * move.y + Vector3.Cross(Up, flat) * move.x, 1) *
                       (crouch ? 1.5f : k.leftShiftKey.isPressed ? 5.8f : 3.4f) * power;
                if (k.spaceKey.wasPressedThisFrame) walk.y = 1;
            }
            height = Mathf.MoveTowards(height, crouch ? .67f : 1.36f, dt * 3.8f);
            left.Buttons(true, active && k != null && k.fKey.isPressed, active && k != null && k.qKey.isPressed,
                         active && k != null && k.tabKey.isPressed, active && k != null && k.homeKey.isPressed);
            right.Buttons(true, active && mouse != null && mouse.rightButton.isPressed,
                          active && mouse != null && mouse.leftButton.isPressed,
                          active && k != null && k.eKey.isPressed, active && k != null && k.rKey.isPressed);
            left.offset = view * new Vector3(-.18f, -.155f, .53f);
            right.offset = view * new Vector3(.15f, -.12f, .56f);
            right.rotation = view;
            left.rotation = view;
            return walk;
        }

#if UNITY_EDITOR
        // Drive the same solver with deterministic eye-relative poses in the Play Mode checks.
        public void ReplayPose(Vector3 leftOffset, Vector3 rightOffset, bool lockLeft = false, bool lockRight = false)
        {
            const float dt = 1f / 72f;
            bool desktop = Desktop;
            try
            {
                Desktop = false;
                beforeRender = false;
                height = .97f;
                left.Buttons(true, lockLeft);
                right.Buttons(true, lockRight);
                left.offset = leftOffset;
                right.offset = rightOffset;
                left.rotation = right.rotation = Quaternion.identity;
                Resize();
                Move(dt, 1, false, Vector3.zero);
                PlaceHands(dt);
                resetPose = false;
            }
            finally
            {
                Desktop = desktop;
            }
        }
#endif
    }
}
