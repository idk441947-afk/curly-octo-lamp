using System;
using UnityEngine;

namespace Mines
{
    [DisallowMultipleComponent]
    public sealed class Game : MonoBehaviour
    {
        // Scene entry point. Tick order is explicit so that interaction always sees
        // the current hand contacts and a button press cannot also strike ore.
        [NonSerialized] public Profile p;
        [NonSerialized] public Mode mode;
        [NonSerialized] public bool god;
        [NonSerialized] public float speed = 1;
        public bool admin { get; private set; }
        public bool Sandbox => mode == Mode.Sandbox;
        public bool Free => Sandbox || admin;
        public World world { get; private set; }
        public Rig rig { get; private set; }
        public Mining mining { get; private set; }
        public Wildlife wildlife { get; private set; }
        public Interface ui { get; private set; }

        Journal journal;
        Profile campaign;
        Soundscape soundscape;
        DispatchPanel notice;
        bool dirty, live;
        string message;
        float saveAt, noticeUntil, highlightUntil, retryLogin;
        int failedPins;
        static readonly int Eye = Shader.PropertyToID("_MinesEye"), Beam = Shader.PropertyToID("_MinesBeam");

        void Awake()
        {
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = ShadowQuality.Disable;
            Time.fixedDeltaTime = 1f / 72f;
            Time.maximumDeltaTime = .08f;
            journal = new Journal(Application.persistentDataPath);
            campaign = journal.Load(s => JsonUtility.FromJson<Profile>(s));
            mode = campaign.lastMode;
            p = Sandbox ? Profile.Sandbox(campaign) : campaign;
            world = new World(this);
            rig = new Rig(this);
            soundscape = new Soundscape(transform);
            mining = new Mining(this);
            wildlife = new Wildlife(this);
            wildlife.Reset();
            ui = new Interface(this);
            notice = new DispatchPanel("Telegraph", 920, 108, .82f, true, 30);
            notice.root.SetParent(rig.head, false);
            notice.root.localRotation = Quaternion.Euler(-19, 0, 0);
            notice.root.gameObject.SetActive(false);
            Physics.SyncTransforms();
            live = true;
            if (journal.Recovered) Say("A save was damaged. Using the last valid record.");
        }

        void Update()
        {
            if (!live) return;
            rig.Tick();
            ui.Tick();
            mining.Tick();
            world.Tick();
            wildlife.Tick();
            var room = world.At(rig.Feet);
            if (room.secret && !p.Discovered(room.id) && (rig.Feet - room.spawn).sqrMagnitude < 121)
                Discover(room.id);
            soundscape.Tick(p.sound, room.depth, room.id == 2);
            if (dirty && Time.unscaledTime >= saveAt) Flush();
        }

        void LateUpdate()
        {
            if (!live) return;
            var head = rig.head;
            var v = head.position; var d = head.forward;
            Shader.SetGlobalVector(Eye, new Vector4(v.x,v.y,v.z,wildlife.NightVision ? 1 : 0));
            Shader.SetGlobalVector(Beam, new Vector4(d.x,d.y,d.z,p.flashlight && p.lightOn ? 1 : 0));
            rig.cam.backgroundColor = RenderSettings.fogColor;
            if (!notice.root.gameObject.activeSelf) return;
            float now = Time.unscaledTime;
            if (noticeUntil <= now) { notice.root.gameObject.SetActive(false); return; }
            if (notice.Dirty) DrawNotice();
            float k = Mathf.Clamp01((noticeUntil - now) * 6);
            float bounce = Mathf.Clamp01((highlightUntil - now) / 2.5f);
            float rise = .013f * Mathf.Sin(16 * bounce) * bounce;
            notice.root.localPosition = new Vector3(0, .383f + rise, 1.05f);
            notice.root.localScale = Vector3.one * (notice.scale * k * (1 + 4 * rise));
        }

        public void Say(string text)
        {
            if (notice == null || string.IsNullOrEmpty(text)) return;
            if (Time.unscaledTime < highlightUntil) return;
            message = text;
            noticeUntil = Time.unscaledTime + 2.65f;
            notice.root.gameObject.SetActive(true);
            DrawNotice();
        }
        void DrawNotice()
        {
            var trim = Art.C(Time.unscaledTime < highlightUntil ? 0xffbc54 : 0x6ef1d8);
            notice.Begin();
            notice.Box(0,0,920,108,Art.C(0x0a171f),18);
            notice.Box(4,24,7,60,trim);
            notice.Box(909,24,7,60,trim);
            var lines = message.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                notice.Label(25,(i+.5f)*108/lines.Length,870,lines.Length > 1 ? 27 : 33,lines[i],trim,.5f);
            notice.End();
        }

        public void Sound(Cue cue, Vector3 at, float volume = 1, float pitch = 1)
        {
            if (p.sound) soundscape?.Play(cue, at, volume, pitch, true);
        }
        public void Ping(Cue cue)
        {
            if (p.sound) soundscape?.Play(cue, Vector3.zero, .85f, 1, false);
        }

        public void Dirty()
        {
            if (!dirty) saveAt = Time.unscaledTime + .35f;
            dirty = true;
            ui?.Invalidate();
        }
        void Flush()
        {
            if (!dirty || journal == null) return;
            campaign.lastMode = mode;
            campaign.sound = p.sound;
            campaign.scares = p.scares;
            try
            {
                journal.Save(campaign, value => JsonUtility.ToJson(value));
                dirty = false;
            }
            catch (Exception e)
            {
                Debug.LogError("Save failed. " + e.Message);
                saveAt = Time.unscaledTime + 8;
                Say("Cannot save. Check free space.");
            }
        }

        public void XP(int amount)
        {
            int before = p.level;
            p.Gain(amount);
            if (before != p.level)
            {
                string info = "LEVEL " + p.level;
                foreach (Room r in world.rooms)
                    if (!r.secret && before < r.level && p.level >= r.level) info += "   /   " + r.name;
                highlightUntil = 0;
                Say(info);
                highlightUntil = Time.unscaledTime + 2.5f;
                DrawNotice();
                Ping(Cue.Level);
                foreach (var h in rig.hands) h.Buzz(.36f,.11f);
            }
            Dirty();
        }
        void Award(int baseXP, int bonus)
        {
            if (bonus > 0)
            {
                Ping(Cue.Chime);
                Say("Commission complete   +" + bonus + " XP");
            }
            XP(baseXP + bonus);
        }
        public void Sold(int cash)
        {
            if (Sandbox)
                for (int i = 0; i < p.ores.Length; i++) p.ores[i] = Math.Max(100,p.ores[i]);
            Award(0, p.Work(sold: cash));
        }
        public void Mined(int ore) => Award(Catalog.OreXP[ore], p.Work(mined: 1));
        public void Survived(int xp) => Award(xp, p.Work(survey: 3));
        public void Discover(int room)
        {
            if (!p.MarkSecret(room)) return;
            int reward = 50 + world.rooms[room].depth * 30;
            Ping(Cue.Secret);
            Say(world.rooms[room].name + " found   +" + reward + " XP");
            Award(reward, p.Work(survey: 6));
        }

        public void Warp(Vector3 feet)
        {
            world.Focus(feet);
            rig.Teleport(feet);
            Physics.SyncTransforms();
        }
        public void Travel(int room)
        {
            if ((uint)room >= world.rooms.Count) return;
            Room r = world.rooms[room];
            if (!Free && room != 0 && (!world.At(rig.Feet).safe ||
                !p.CanEnter(r.level) || (r.secret && !p.Discovered(room))))
            {
                Ping(Cue.Denied);
                Say("Use the Lift House for unlocked destinations");
                return;
            }
            Warp(r.spawn);
            Ping(Cue.Warp);
            Say(r.name);
        }
        public void SetMode(Mode next)
        {
            if (mode == next) return;
            Flush();
            mode = next;
            p = Sandbox ? Profile.Sandbox(campaign) : campaign;
            Warp(world.rooms[0].spawn);
            mining.Reset();
            wildlife.Reset();
            god = false;
            speed = 1;
            Dirty();
            Ping(Cue.Warp);
            Say(Sandbox ? "Sandbox   /   Separate inventory" : mode + " mode");
        }
        public void SetMonster(bool value)
        {
            if (value && !Free && mode != Mode.Monster) return;
            wildlife.SetMonster(value);
            ui?.Invalidate();
        }
        public bool Login(string pin)
        {
            if (Time.realtimeSinceStartup < retryLogin)
            {
                Say("Wait " + Mathf.CeilToInt(retryLogin - Time.realtimeSinceStartup) + "s to retry");
                return false;
            }
            if (!OwnerKey.Verify(pin))
            {
                failedPins++;
                Ping(Cue.Denied);
                Say("Incorrect owner PIN");
                if (failedPins >= 3) retryLogin = Time.realtimeSinceStartup + Mathf.Min(60, failedPins * 3);
                return false;
            }
            failedPins = 0;
            admin = true;
            ui?.Invalidate();
            return true;
        }
        public void Logout()
        {
            admin = god = false;
            speed = 1;
            if (wildlife != null && !Sandbox && mode != Mode.Monster) SetMonster(false);
            ui?.Invalidate();
        }
        void OnApplicationPause(bool paused)
        {
            if (paused && live)
            {
                Flush();
                if (admin) Logout();
            }
        }
        void OnApplicationFocus(bool focused) { if (!focused && live) Flush(); }
        void OnApplicationQuit() => Flush();
        void OnDestroy()
        {
            live = false;
            Flush();
            notice?.Dispose();
            ui?.Dispose();
            rig?.Dispose();
            wildlife?.Dispose();
            world?.Dispose();
            mining?.Dispose();
            soundscape?.Dispose();
            Art.Dispose();
        }
    }
}
