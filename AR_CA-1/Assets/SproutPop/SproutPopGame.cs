using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace SproutPop
{
    [DefaultExecutionOrder(-1000)]
    public sealed class SproutPopGame : MonoBehaviour
    {
        public enum Phase { Scan, Placing, Ready, Playing, Paused, Won, TimeUp }
        public const int Goal = 12;
        public const float Duration = 45;
        public const string RecordKey = "SproutPop.Best";
        public static readonly Vector3[] Holes =
        {
            new(-10, 4, 4), new(0, 4, 6), new(10, 4, 4),
            new(-5.7f, 4, -6), new(5.7f, 4, -6)
        };

        public Camera arCamera;
        public ARSession session;
        public ARRaycastManager raycasts;
        public ARPlaneManager planes;
        public ARAnchorManager anchors;
        public Transform garden;
        public Transform[] critters;
        public GardenHud hud;
        public Material practiceSky;
        public bool CanReturnToAR => Practice && !Application.isEditor && Application.platform == RuntimePlatform.Android;

        public Phase State { get; private set; }
        public int Target { get; private set; }
        public int Catches { get; private set; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public int Best { get; private set; }
        public float Seconds { get; private set; }
        public bool TrackingLost { get; private set; }
        public bool Practice { get; private set; }

        readonly List<ARRaycastHit> hits = new(12);
        readonly int[] slots = { 0, 4, 2 };
        readonly Vector3[] origins = new Vector3[3];
        readonly AudioClip[] tones = new AudioClip[4];
        Camera view;
        AudioSource speaker;
        ARAnchor anchor;
        float hop, nextScan, feedbackUntil, motion, nextPick;
        bool validPose, suspended, missingAnchor;
        string feedback;
        int highlighted = -1;

        void Awake()
        {
            Best = PlayerPrefs.GetInt(RecordKey);
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            for (int i = 0; i < tones.Length; i++)
                tones[i] = Tone(i == 0 ? 175 : 440 * Mathf.Pow(1.26f, i));

            view = arCamera;
            garden.gameObject.SetActive(false);
            if (Application.isEditor || Application.platform != RuntimePlatform.Android)
            {
                EnterPractice();
                return;
            }
            // Baked geometry stays on the GPU. Picking uses projected centers, never vertex data.
            foreach (var filter in garden.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh.isReadable) filter.sharedMesh.UploadMeshData(true);
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            Scan();
        }

        static AudioClip Tone(float frequency)
        {
            const int rate = 22050;
            float[] samples = new float[3969];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = .25f * Mathf.Sin(2 * Mathf.PI * frequency * t)
                    * Mathf.Min(1, t * 200) * Mathf.Exp(-24 * t);
            }
            var clip = AudioClip.Create("Pop", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDestroy()
        {
            foreach (var clip in tones) if (clip) Destroy(clip);
        }

        void EnterPractice()
        {
            Practice = true;
            session.gameObject.SetActive(false);
            raycasts.gameObject.SetActive(false);
            view = new GameObject("Garden preview", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            view.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color32(21, 66, 71, 255);
            view.nearClipPlane = .02f;
            view.orthographic = true;
            var sky = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sky.GetComponent<Collider>());
            sky.name = "Evening sky";
            sky.transform.SetParent(view.transform, false);
            sky.transform.localPosition = Vector3.forward * 4;
            sky.transform.localScale = new Vector3(8, 8, 1);
            sky.GetComponent<MeshRenderer>().sharedMaterial = practiceSky;
            view.transform.position = new Vector3(0, .8f, -.86f);
            view.transform.LookAt(Vector3.up * .04f);
            garden.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Ready();
        }

        void Scan()
        {
            garden.SetParent(null, true);
            if (anchor) anchors.TryRemoveAnchor(anchor);
            anchor = null;
            missingAnchor = validPose = TrackingLost = false;
            garden.gameObject.SetActive(false);
            planes.enabled = true;
            State = Phase.Scan;
            nextScan = 0;
            feedbackUntil = 0;
        }

        void PreviewPlacement()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + .08f;
            validPose = false;
            if (ARSession.state == ARSessionState.SessionTracking &&
                raycasts.Raycast(new Vector2(view.pixelWidth * .5f, view.pixelHeight * .5f), hits,
                    TrackableType.PlaneWithinPolygon))
            {
                foreach (var hit in hits)
                {
                    if (hit.trackable is not ARPlane plane || plane.alignment != PlaneAlignment.HorizontalUp ||
                        plane.trackingState != TrackingState.Tracking || hit.distance < .32f || hit.distance > 1.6f)
                        continue;
                    Vector3 forward = Vector3.ProjectOnPlane(hit.pose.position - view.transform.position, Vector3.up);
                    if (forward.sqrMagnitude < .0001f)
                        forward = Vector3.Cross(view.transform.right, Vector3.up);
                    garden.SetPositionAndRotation(hit.pose.position, Quaternion.LookRotation(forward));
                    validPose = true;
                    break;
                }
            }
            garden.gameObject.SetActive(validPose);
        }

        async void Place()
        {
            State = Phase.Placing;
            try
            {
                var result = await anchors.TryAddAnchorAsync(new Pose(garden.position, garden.rotation));
                if (!this) return;
                if (result.status.IsSuccess() && result.value)
                {
                    anchor = result.value;
                    garden.SetParent(anchor.transform, true);
                    planes.enabled = false;
                    Ready();
                    return;
                }
            }
            catch (System.Exception error)
            {
                if (!this) return;
                Debug.LogWarning("Garden placement failed: " + error.Message);
            }
            Scan();
            Feedback("Try another spot");
        }

        void Ready()
        {
            State = Phase.Ready;
            garden.gameObject.SetActive(true);
            hop = 0;
            feedbackUntil = 0;
            highlighted = -1;
            AnimateGarden(0);
        }

        void Begin()
        {
            Seconds = Duration;
            nextPick = 0;
            Catches = Score = Streak = 0;
            feedbackUntil = 0;
            highlighted = -1;
            Target = Random.Range(0, 3);
            State = Phase.Playing;
            hop = 0;
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused && State == Phase.Playing) State = Phase.Paused;
        }

        void Update()
        {
            if (suspended) return;
            if (Practice)
                view.orthographicSize = Mathf.Max(.34f, .232f / view.aspect);
            if (State == Phase.Scan) PreviewPlacement();
            if (!Practice && State != Phase.Scan && State != Phase.Placing)
            {
                missingAnchor = !anchor;
                TrackingLost = missingAnchor || ARSession.state != ARSessionState.SessionTracking ||
                               anchor.trackingState != TrackingState.Tracking;
                garden.gameObject.SetActive(!TrackingLost);
                if (TrackingLost && State == Phase.Playing) State = Phase.Paused;
            }
            float dt = Time.unscaledDeltaTime;
            if (State == Phase.Playing)
            {
                Seconds = Mathf.Max(0, Seconds - dt);
                if (Seconds <= 0) Finish(Phase.TimeUp);
            }
            if (garden.gameObject.activeSelf && State != Phase.Paused) AnimateGarden(dt);
            string message = Time.unscaledTime < feedbackUntil ? feedback : null;
            hud.Refresh(this, validPose, missingAnchor, message);
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
                Tap(pointer.position.ReadValue());
        }

        public void Tap(Vector2 point)
        {
            if (State == Phase.Placing || suspended) return;
            if (hud.SecondaryHit(point))
            {
                if (State == Phase.Scan) EnterPractice();
                else if (State == Phase.Playing) State = Phase.Paused;
                else if (CanReturnToAR && State == Phase.Ready)
                {
                    view.gameObject.SetActive(false);
                    Destroy(view.gameObject);
                    Practice = false;
                    view = arCamera;
                    session.gameObject.SetActive(true);
                    raycasts.gameObject.SetActive(true);
                    Scan();
                }
                else if (Practice) Ready();
                else Scan();
                return;
            }
            if (TrackingLost) return;
            if (State == Phase.Scan)
            {
                if (validPose && hud.PrimaryHit(point) && ARSession.state == ARSessionState.SessionTracking)
                    Place();
                return;
            }
            if (hud.PrimaryHit(point))
            {
                if (State == Phase.Paused) State = Phase.Playing;
                else if (State != Phase.Playing) Begin();
                return;
            }
            if (State != Phase.Playing || hop > 0 || Time.unscaledTime < nextPick) return;
            int picked = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < critters.Length; i++)
            {
                Vector3 center = critters[i].TransformPoint(0, 2.55f, 0);
                Vector3 pixel = view.WorldToScreenPoint(center);
                if (pixel.z <= 0) continue;
                Vector2 edge = view.WorldToScreenPoint(center + view.transform.right * .043f);
                float radius = Mathf.Max(Vector2.Distance(pixel, edge), Mathf.Min(view.pixelWidth, view.pixelHeight) * .036f);
                float distance = Vector2.Distance(point, pixel);
                if (distance < radius && distance < nearest)
                {
                    picked = i;
                    nearest = distance;
                }
            }
            if (picked >= 0) Catch(picked);
        }

        void Catch(int picked)
        {
            highlighted = picked;
            if (picked != Target)
            {
                Streak = 0;
                nextPick = Time.unscaledTime + .12f;
                speaker.PlayOneShot(tones[0]);
                Feedback("Oops!  Streak reset");
                return;
            }
            Catches++;
            Streak++;
            int multiplier = Mathf.Min(3, Streak);
            Score += 10 * multiplier;
            speaker.PlayOneShot(tones[multiplier]);
            Feedback("+" + 10 * multiplier + "   •   x" + multiplier);
            if (Catches == Goal)
            {
                Finish(Phase.Won);
                return;
            }
            Target = (Target + Random.Range(1, 3)) % 3;
            // Move two critters to the two vacant holes. The new target always moves.
            int empty = Random.Range(0, Holes.Length);
            int other = 3 - picked - Target;
            for (int i = 0; i < 3; i++) origins[i] = Holes[slots[i]];
            int first = -1;
            for (int i = 0; i < Holes.Length; i++)
            {
                int slot = (empty + i) % Holes.Length;
                if (slot == slots[picked] || slot == slots[Target] || slot == slots[other]) continue;
                if (first < 0) first = slot;
                else
                {
                    slots[Target] = first;
                    slots[picked] = slot;
                    break;
                }
            }
            hop = 1;
        }

        void AnimateGarden(float dt)
        {
            motion += dt;
            hop = Mathf.Max(0, hop - dt / .32f);
            for (int i = 0; i < critters.Length; i++)
            {
                Transform critter = critters[i];
                Vector3 destination = Holes[slots[i]];
                Vector3 p = Vector3.Lerp(destination, origins[i], Mathf.SmoothStep(0, 1, hop));
                if (origins[i] != destination) p.y += (i == highlighted ? 9 : 5) * Mathf.Sin(hop * Mathf.PI);
                p.y += .18f * Mathf.Sin(motion * 4 + i * 2);
                critter.localPosition = p;
                Vector3 away = critter.position - view.transform.position;
                if (view.orthographic) away = view.transform.forward;
                away.y = 0;
                if (away.sqrMagnitude > .00001f)
                    critter.rotation = Quaternion.LookRotation(away) * Quaternion.Euler(22, 0, Mathf.Sin(motion * 3 + i) * 4);
                float bounce = i == highlighted ? Mathf.Clamp01((feedbackUntil - Time.unscaledTime) * 2) : 0;
                float scale = 1 + .13f * bounce * Mathf.Sin(22 * bounce);
                critter.localScale = new Vector3(1 / scale, scale, 1 / scale);
            }
        }

        void Feedback(string value)
        {
            feedback = value;
            feedbackUntil = Time.unscaledTime + .7f;
        }

        void Finish(Phase result)
        {
            State = result;
            feedbackUntil = 0;
            if (Score <= Best) return;
            Best = Score;
            PlayerPrefs.SetInt(RecordKey, Best);
            PlayerPrefs.Save();
        }
    }
}