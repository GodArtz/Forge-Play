using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Aplica hora, clima, bancada de luz e lente, e devolve a cena ao que era.
    /// O efeito é só visual: nada aqui empurra o avatar.
    /// </summary>
    internal sealed class LabSky : IDisposable {
        private const float ReflectionDelay = 0.4f;

        /// <summary>O ambiente da cena antes do Forge mexer.</summary>
        private sealed class Before {
            private readonly Material _sky = RenderSettings.skybox;
            private readonly Light _sun = RenderSettings.sun;
            private readonly AmbientMode _mode = RenderSettings.ambientMode;
            private readonly Color _up = RenderSettings.ambientSkyColor, _side = RenderSettings.ambientEquatorColor, _down = RenderSettings.ambientGroundColor, _flat = RenderSettings.ambientLight, _fogColor = RenderSettings.fogColor;
            private readonly float _power = RenderSettings.ambientIntensity, _mirror = RenderSettings.reflectionIntensity, _density = RenderSettings.fogDensity, _near = RenderSettings.fogStartDistance, _far = RenderSettings.fogEndDistance;
            private readonly bool _fog = RenderSettings.fog;
            private readonly FogMode _fogMode = RenderSettings.fogMode;
            private readonly DefaultReflectionMode _reflection = RenderSettings.defaultReflectionMode;
            private readonly SphericalHarmonicsL2 _probe = RenderSettings.ambientProbe;

            public void Restore() {
                RenderSettings.skybox = _sky;
                RenderSettings.sun = _sun;
                RenderSettings.ambientMode = _mode;
                RenderSettings.ambientLight = _flat;
                RenderSettings.ambientSkyColor = _up;
                RenderSettings.ambientEquatorColor = _side;
                RenderSettings.ambientGroundColor = _down;
                RenderSettings.ambientIntensity = _power;
                RenderSettings.reflectionIntensity = _mirror;
                RenderSettings.fog = _fog;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogMode = _fogMode;
                RenderSettings.fogDensity = _density;
                RenderSettings.fogStartDistance = _near;
                RenderSettings.fogEndDistance = _far;
                RenderSettings.defaultReflectionMode = _reflection;
                DynamicGI.UpdateEnvironment();
                RenderSettings.ambientProbe = _probe;
            }
        }

        private readonly PlaySession _session;
        private readonly Transform _root;
        private readonly Quaternion _north;
        private readonly Material _sky, _studio, _image, _drop;
        private readonly Texture2D _dot;
        private readonly Light _sun;
        private readonly Light[] _bench = new Light[3];
        private readonly ParticleSystem _rain, _snow, _splash;
        private readonly List<(float at, Vector3 where)> _hits = new List<(float, Vector3)>();
        private float _clock;
        private readonly LabLens _lens;
        private readonly LabStorm _storm = new LabStorm();
        private readonly List<Light> _asleep = new List<Light>();
        private readonly Camera _camera;
        private readonly CameraClearFlags _cleared;
        private readonly ReflectionProbe _mirror;
        private readonly Light _loose;
        private readonly LabShots _shots;
        private readonly Material _bulb;
        private Before _before;
        private string _applied;
        private float _refresh, _owed, _gloom = 1f;
        private Vector2 _drift;
        private bool _unsaved, _lit;
        private float _sunPower;
        private Color _up, _side, _down, _mist;

        /// <summary>A luz que se leva na mão.</summary>
        public Thing Loose { get; }
        internal LabStorm Storm => _storm;

        /// <param name="north">Frente da sala: as direções das luzes e do sol partem dela.</param>
        public LabSky(PlaySession session, Transform parent, Quaternion north, Camera camera) {
            _session = session;
            _north = north;
            _root = new GameObject("Ambiente").transform;
            _root.SetParent(parent, false);
            _sky = new Material(Shader.Find("Hidden/GodArtz/Forge/Sky"));
            _studio = new Material(Shader.Find("Hidden/GodArtz/Forge/StudioSky"));
            // Os metais refletem o céu escolhido. O reflexo da cena o Unity só refaz ao gravar a iluminação.
            _mirror = new GameObject("Reflexo do céu").AddComponent<ReflectionProbe>();
            _mirror.transform.SetParent(_root, false);
            _mirror.mode = ReflectionProbeMode.Realtime;
            _mirror.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _mirror.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _mirror.clearFlags = ReflectionProbeClearFlags.Skybox;
            _mirror.cullingMask = 0;
            _mirror.resolution = 256;
            _mirror.hdr = true;
            _mirror.importance = 100;
            _mirror.size = Vector3.one * 1000f;
            _mirror.enabled = false;
            _image = new Material(Shader.Find("Hidden/GodArtz/Forge/SkyImage"));
            _camera = camera;
            _cleared = camera.clearFlags;
            _sun = Lamp("Sol", LightType.Directional);
            _sun.enabled = false;
            for (var i = 0; i < 3; i++) {
                _bench[i] = Lamp(Lab.LightNames[i], LightType.Spot);
                _bench[i].spotAngle = 70f;
                _bench[i].innerSpotAngle = 40f;
                _bench[i].enabled = false;
            }

            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Luz móvel";
            bulb.transform.SetParent(_root, false);
            bulb.transform.localScale = Vector3.one * 0.1f;
            _bulb = new Material(Shader.Find("Unlit/Color"));
            var shown = bulb.GetComponent<Renderer>();
            shown.sharedMaterial = _bulb;
            // A luz nasce dentro da esfera, que a taparia.
            shown.shadowCastingMode = ShadowCastingMode.Off;
            _loose = bulb.AddComponent<Light>();
            _loose.type = LightType.Point;
            _loose.shadowBias = 0.03f;
            Loose = new Thing(bulb.transform, false);
            bulb.SetActive(false);
            LabPast.Clear();
            LabPast.Lamp = bulb.transform;
            _shots = new LabShots(_root, north);

            _dot = new Texture2D(32, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < 32; y++)
                for (var x = 0; x < 32; x++)
                    _dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f)));
            _dot.Apply();
            _drop = new Material(Shader.Find("Sprites/Default")) { mainTexture = _dot };
            _rain = Particles("Chuva", 3000, ParticleSystemRenderMode.Stretch);
            _snow = Particles("Neve", 4000, ParticleSystemRenderMode.Billboard);
            _splash = Particles("Respingo", 1500, ParticleSystemRenderMode.Billboard);
            var pull = _splash.main;
            pull.gravityModifier = 0.9f;
            _lens = camera.gameObject.AddComponent<LabLens>();
            _lens.enabled = false;
            Camera.onPreCull += Spare;
        }

        private readonly Plane[] _view = new Plane[6];

        /// <summary>No estúdio sem cenário só os avatares fazem sombra. Com o chão deles e eles fora da vista, desenhá-la não mudaria nada na tela.</summary>
        private bool Unseen(Camera c) {
            if (c != _camera || !Studio.Painting || Studio.Look.scene != StudioScene.None || Studio.Look.extra != StudioExtra.None || _session.Walk is not { } walk) return false;
            GeometryUtility.CalculateFrustumPlanes(c, _view);
            var tall = _session.Body.EyeHeight * 1.5f;
            // Até onde a sombra cai, para o lado oposto ao sol.
            var ray = _sun.transform.forward;
            var fall = new Vector3(ray.x, 0f, ray.z) * (tall / Mathf.Max(0.25f, -ray.y));
            // Em primeira pessoa o próprio corpo está em volta da câmera: dele só conta o chão.
            if (Sees(_session.Avatar.transform.position, walk.View.View != ViewMode.First)) return false;
            foreach (var other in FixedCopies.All) if (Sees(other.Avatar.transform.position, true)) return false;
            if (walk.Model != null) foreach (var m in walk.Model.Cast) if (m.Present && Sees(m.copy.Avatar.transform.position, true)) return false;
            return true;

            bool Sees(Vector3 feet, bool body) => Meets(feet, feet + fall) || body && Meets(feet, feet + Vector3.up * tall);

            // Um traço grosso, da largura de um corpo, toca o que a câmera vê?
            bool Meets(Vector3 from, Vector3 to) {
                foreach (var p in _view) if (Mathf.Max(p.GetDistanceToPoint(from), p.GetDistanceToPoint(to)) < tall * -0.28f) return false;
                return true;
            }
        }

        private int _lit3 = -1;
        /// <summary>No estúdio leve, só para quem anda e para os espelhos: o sol fica sem sombra e as 3 luzes, que são de quem posa, não pintam você. As fotos têm tudo.</summary>
        private void Spare(Camera c) {
            var lean = Studio.Lean && Studio.Painting && (c == _camera || MirrorView.IsEye(c));
            var shadow = lean || Unseen(c) ? LightShadows.None : Lab.Quality == LabQuality.Light ? LightShadows.Hard : LightShadows.Soft;
            if (_sun.shadows != shadow) _sun.shadows = shadow;
            var walk = _session.Walk;
            var mask = lean && walk?.Model is { Present: true } ? ~walk.SelfMask : -1;
            if (mask == _lit3) return;
            _lit3 = mask;
            foreach (var l in _bench) l.cullingMask = mask;
        }

        private Light Lamp(string name, LightType type) {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(_root, false);
            l.type = type;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.3f;
            return l;
        }

        private ParticleSystem Particles(string name, int max, ParticleSystemRenderMode mode) {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.playOnAwake = false;
            var emission = p.emission;
            emission.enabled = false;
            var shape = p.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _drop;
            r.renderMode = mode;
            r.velocityScale = 0.05f;
            r.lengthScale = 1f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            p.Play();
            return p;
        }

        /// <param name="feet">Onde está o avatar: a bancada acompanha.</param>
        public void Tick(Vector3 feet, Camera camera, float dt) {
            var look = Lab.Look;
            // Por minuto: a cada quadro o céu seria refeito à toa.
            if (look.sync) look.hour = Mathf.Floor((float)DateTime.Now.TimeOfDay.TotalMinutes) / 60f;
            _drift += new Vector2(0.3f, 1f) * (look.wind * 0.0016f * dt);
            _sky.SetVector("_Drift", _drift);

            var start = Time.realtimeSinceStartup;
            for (var shot = _shots.Next(); shot != null; shot = LabShots.Rush && Time.realtimeSinceStartup - start < 0.05f ? _shots.Next() : null) Snap(shot);
            var changed = Changed(look);
            LabPast.Tick(changed);
            if (changed) {
                _applied = _now;
                Apply(look);
                _refresh = ReflectionDelay;
                _unsaved = Studio.Inside;
            }
            // O reflexo do céu nos metais é caro: só depois que o controle para de mexer.
            if (_refresh > 0f && (_refresh -= dt) <= 0f) {
                if (_before != null) DynamicGI.UpdateEnvironment();
                // Os doze visuais do estúdio continuam com o reflexo com que foram feitos.
                _mirror.enabled = _before != null && !Rest.Inside && (!Studio.Painting || Studio.Look.back == StudioBack.Image || Studio.Look.scene != StudioScene.None);
                if (_mirror.enabled) _mirror.RenderProbe();
                if (_unsaved) Studio.Store();
                _unsaved = false;
            }
            if (Rest.Inside && _before != null) {
                RenderSettings.ambientSkyColor = Rest.Up;
                RenderSettings.ambientEquatorColor = Rest.Side;
                RenderSettings.ambientGroundColor = Rest.Down;
                _lens.Room();
            }
            _lens.Tick(dt);
            Flash(look, camera.transform.eulerAngles.y, dt);

            Aim(feet, _session.Body.EyeHeight);
            Fall(look, camera.transform.position, dt);
        }

        /// <summary>As luzes da bancada em volta de quem é iluminado.</summary>
        private void Aim(Vector3 feet, float eye) {
            for (var i = 0; i < 3; i++) {
                var l = _bench[i];
                if (!l.enabled) continue;
                var s = Lab.Light(i);
                var at = feet + _north * Quaternion.Euler(0f, s.around, 0f) * Vector3.forward * s.away + Vector3.up * s.height;
                l.transform.SetPositionAndRotation(at, Quaternion.LookRotation(feet + Vector3.up * eye * 0.7f - at));
            }
        }

        /// <summary>Tira uma das fotos dos botões: monta a luz dela, fotografa e desfaz, tudo antes de a tela ser desenhada.</summary>
        private void Snap(LabShots.Shot s) {
            var mine = Lab.Look;
            var sky = Skies.Now;
            Lab.Put(s.look());
            if (s.sky >= 0) Skies.Recall(new Skies.Mark { own = s.sky });
            Apply(Lab.Look);
            Aim(_shots.Feet, 1.5f);
            _shots.Render(s, Lab.Look);
            Lab.Put(mine);
            if (s.sky >= 0) Skies.Recall(sky);
            Apply(mine);
        }

        /// <summary>Uma luz de prova: monta só a luz geral e um sol, chama quem fotografa e desfaz antes de a tela ser desenhada.</summary>
        internal void Strike(Color around, Color sun, float power, Quaternion from, Action shoot) {
            var mine = Lab.Look;
            var off = new LabLight();
            Lab.Put(new LabLook { mode = LabMode.Neutral, key = off, fill = off, rim = off, lamp = off });
            try {
                Apply(Lab.Look);
                RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = around;
                RenderSettings.fog = false;
                RenderSettings.reflectionIntensity = around.maxColorComponent;
                _sun.enabled = power > 0f;
                _sun.transform.rotation = from;
                _sun.color = sun;
                _sun.intensity = power;
                shoot();
            } finally {
                Lab.Put(mine);
                Apply(mine);
            }
        }

        private string _now;
        private float _checkAt, _busyUntil;
        private bool _wasInside, _wasPainting, _wasResting;

        /// <summary>Comparar tudo a cada quadro gasta memória: parado olha dez vezes por segundo, e com algo mexendo, sempre.</summary>
        private bool Changed(LabLook look) {
            var t = Time.unscaledTime;
            if (t < _checkAt && t > _busyUntil && _wasInside == Studio.Inside && _wasPainting == Studio.Painting && _wasResting == Rest.Inside) return false;
            _checkAt = t + 0.1f;
            _wasInside = Studio.Inside;
            _wasPainting = Studio.Painting;
            _wasResting = Rest.Inside;
            _now = JsonUtility.ToJson(look) + Lab.Quality + (_wasResting ? "quarto" : "");
            if (Skies.Image != null) _now += Skies.Image.GetInstanceID();
            if (Studio.Inside) _now += JsonUtility.ToJson(Studio.Look);
            if (_now == _applied) return false;
            _busyUntil = t + 0.5f;
            return true;
        }

        private static bool Falls(LabLook look) => look.weather == Weather.Rain || look.weather == Weather.Storm;

        /// <summary>O relâmpago clareia o céu, a neblina e a luz ambiente por um instante, e tudo volta ao que o clima pediu.</summary>
        private void Flash(LabLook look, float yaw, float dt) {
            var on = !Studio.Painting && !Rest.Inside && look.mode == LabMode.Sky && look.weather == Weather.Storm;
            _storm.Tick(on, look.amount, yaw, dt);
            var light = _storm.Light;
            if (light < 0.004f) light = 0f;
            if (light <= 0f && !_lit) return;
            _lit = light > 0f;
            var to = Quaternion.Euler(0f, _storm.Around, 0f) * Vector3.forward;
            _sky.SetVector("_Flash", new Vector4(to.x, to.z, _storm.Shape, light));
            // Fora da tempestade quem manda na luz é o clima novo, que já foi aplicado.
            if (!on) return;
            var glow = new Color(0.72f, 0.8f, 1f) * light;
            _sun.intensity = _sunPower + light * 0.5f;
            RenderSettings.ambientSkyColor = _up + glow * 0.55f;
            RenderSettings.ambientEquatorColor = _side + glow * 0.4f;
            RenderSettings.ambientGroundColor = _down + glow * 0.2f;
            RenderSettings.fogColor = _mist + glow * 0.3f;
        }

        private void Sleep(bool on) {
            if (on == _asleep.Count > 0) return;
            if (!on) {
                foreach (var l in _asleep) if (l != null) l.enabled = true;
                _asleep.Clear();
                return;
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
                // As luzes do avatar são do avatar, e as do laboratório já são nossas.
                if (!l.enabled || l.transform.IsChildOf(_root) || l.transform.IsChildOf(_session.Avatar.transform) || l.GetComponentInParent<LabOwn>() != null) continue;
                l.enabled = false;
                _asleep.Add(l);
            }
        }

        private void Apply(LabLook look) {
            for (var i = 0; i < 3; i++) Tune(_bench[i], Lab.Light(i));
            Tune(_loose, Lab.Light(3));
            _loose.gameObject.SetActive(Lab.Light(3).on);
            _bulb.color = _loose.color;
            if (Rest.Inside) { Indoors(); return; }
            _lens.Use(look);
            if (Studio.Painting) { Backdrop(Studio.Look); return; }
            _camera.clearFlags = look.mode == LabMode.Scene ? _cleared : CameraClearFlags.Skybox;
            if (look.mode == LabMode.Scene) {
                Sleep(false);
                _sun.enabled = false;
                _before?.Restore();
                _before = null;
                _gloom = 1f;
                return;
            }
            _before ??= new Before();
            Sleep(true);
            _sun.enabled = true;
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            if (look.mode == LabMode.Image && Skies.Image != null) Panorama(look);
            else if (look.mode == LabMode.Neutral) Plain(look);
            else Outside(look);
        }

        /// <summary>O céu é uma imagem, e a luz do mapa sai dela.</summary>
        private void Panorama(LabLook look) {
            var s = Skies.Light;
            var cube = Skies.Image is Cubemap;
            var power = look.skyPower;
            // A imagem gira junto com a sala: 0 é sempre a mesma vista.
            var turn = look.skyTurn + _north.eulerAngles.y;
            var mist = Mathf.Clamp01(look.fog) * 0.85f;
            Color up = s.up * power, side = s.side * power, down = s.down * power;
            _image.SetTexture(cube ? "_Cube" : "_Map", Skies.Image);
            _image.SetVector("_Set", new Vector4(cube ? 1f : 0f, turn * Mathf.Deg2Rad, s.gain * Mathf.GammaToLinearSpace(power), mist));
            _image.SetVector("_Mist", side.linear);
            RenderSettings.skybox = _image;
            RenderSettings.ambientSkyColor = up;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = Color.Lerp(down, side, 0.25f);
            Shine(s, turn, 1.2f * look.skySun * power);
            RenderSettings.fog = look.fog > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = look.fog * 0.1f;
            RenderSettings.fogColor = side;
            Shader.SetGlobalVector("_FsLabHorizon", side.linear);
            Shader.SetGlobalVector("_FsLabGround", Color.Lerp(down, side, 0.4f).linear);
            _gloom = 1f;
        }

        /// <summary>A parte mais clara da imagem vira uma luz com sombra.</summary>
        private void Shine(Skies.Shine s, float turn, float power) {
            _sun.enabled = s.force * power > 0.01f;
            _sun.transform.rotation = Quaternion.LookRotation(-Skies.Turned(s.from, turn));
            _sun.color = s.sun;
            _sun.intensity = s.force * power;
            _sun.shadowStrength = 0.85f;
        }

        /// <summary>No quarto não entra céu, sol nem bancada: a luz é a dele, que muda a cada quadro.</summary>
        private void Indoors() {
            _before ??= new Before();
            Sleep(true);
            foreach (var l in _bench) l.enabled = false;
            _sun.enabled = false;
            _mirror.enabled = false;
            _lens.Use(Rest.Lens);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.25f;
            RenderSettings.fog = false;
            _gloom = 1f;
        }

        private void Backdrop(StudioLook s) {
            _before ??= new Before();
            Sleep(true);
            _camera.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = _studio;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            StudioSet.Ambient(s, out var up, out var side, out var down);
            RenderSettings.ambientSkyColor = up;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = down;
            // De cima e da frente de quem está na plataforma.
            _sun.enabled = s.sun > 0f;
            _sun.transform.rotation = _north * Quaternion.Euler(48f, 205f, 0f);
            _sun.color = Color.white;
            _sun.intensity = s.sun;
            _sun.shadowStrength = 0.6f;
            if (s.back == StudioBack.Image && Skies.Image != null) {
                // Quem ilumina é a imagem; a luz geral continua a mandar na força da luz com sombra.
                var sky = Skies.Light;
                RenderSettings.ambientSkyColor = sky.up * s.ambient;
                RenderSettings.ambientEquatorColor = sky.side * s.ambient;
                RenderSettings.ambientGroundColor = sky.down * s.ambient;
                if (sky.force > 0.1f) Shine(sky, s.imageTurn + _north.eulerAngles.y, s.sun * 1.4f);
            }
            RenderSettings.fog = s.fog > 0f && s.back != StudioBack.Green;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = s.fog * 0.1f;
            RenderSettings.fogColor = s.b.Rgb;
            _gloom = 1f;
        }

        internal static void Tune(Light l, LabLight s) {
            l.enabled = s.on && s.power > 0f;
            l.intensity = s.power;
            l.color = Mathf.CorrelatedColorTemperatureToRGB(s.kelvin) * Color.HSVToRGB(Mathf.Repeat(s.hue, 1f), Mathf.Clamp01(s.tint), 1f);
            l.range = s.range;
            l.shadows = !s.shadow || Lab.Quality == LabQuality.Light ? LightShadows.None : LightShadows.Soft;
        }

        private void Plain(LabLook look) {
            var gray = new Color(0.5f, 0.5f, 0.5f);
            Paint(gray, gray, new Color(0.4f, 0.4f, 0.4f), gray, 0f, 0f);
            _sky.SetVector("_SunDir", Vector4.zero);
            _sky.SetVector("_MoonDir", Vector4.zero);
            _sky.SetFloat("_Stars", 0f);
            _sun.transform.rotation = _north * Quaternion.Euler(42f, -28f, 0f);
            _sun.color = Color.white;
            _sun.intensity = 0.9f;
            _sun.shadowStrength = 0.6f;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.6f, 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.42f, 0.42f);
            RenderSettings.fog = false;
            _gloom = 1f;
        }

        private void Paint(Color top, Color horizon, Color ground, Color cloud, float cover, float haze) {
            _sky.SetColor("_Top", top);
            _sky.SetColor("_Horizon", horizon);
            _sky.SetColor("_Ground", ground);
            _sky.SetColor("_CloudColor", cloud);
            _sky.SetFloat("_Cover", cover);
            _sky.SetFloat("_Haze", haze);
            // O chão do estúdio, com o céu ao fundo, termina nestas duas cores.
            Shader.SetGlobalVector("_FsLabHorizon", horizon.linear);
            // O piso do estúdio some no horizonte com a cor dele, e não com a da terra do mapa.
            Shader.SetGlobalVector("_FsLabGround", Color.Lerp(Studio.Look.floor.Rgb * Mathf.Clamp01(horizon.maxColorComponent + 0.1f), horizon, 0.35f + Mathf.Clamp01(haze * 1.6f) * 0.65f).linear);
        }

        private void Outside(LabLook look) {
            // Nasce às 6, passa no alto ao meio-dia e se põe às 18.
            var turn = (look.hour - 6f) / 12f * Mathf.PI;
            var high = Mathf.Sin(turn) * 62f;
            var sunAt = Quaternion.Euler(-high, 90f + (look.hour - 12f) * 12f + 90f, 0f);
            var day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7f, 12f, high));
            var gold = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(high - 3f) / 16f);

            float a = look.amount, cover, fog, dim;
            switch (look.weather) {
                case Weather.Cloudy: cover = Mathf.Lerp(0.45f, 1f, a); fog = 0.002f * a; dim = 0.8f * cover; break;
                case Weather.Rain: cover = Mathf.Lerp(0.85f, 1f, a); fog = 0.018f * a; dim = 0.9f; break;
                case Weather.Storm: cover = 1f; fog = 0.01f + 0.014f * a; dim = 0.95f; break;
                case Weather.Snow: cover = Mathf.Lerp(0.75f, 1f, a); fog = 0.03f * a; dim = 0.75f; break;
                case Weather.Fog: cover = 0.7f; fog = 0.015f + 0.13f * a; dim = 0.8f; break;
                case Weather.Heat: cover = 0.05f; fog = 0.004f * a; dim = 0f; break;
                default: cover = Mathf.Lerp(0f, 0.45f, a); fog = 0f; dim = 0.1f * a; break;
            }
            fog += look.fog * 0.1f;

            var top = Color.Lerp(new Color(0.015f, 0.025f, 0.075f), new Color(0.18f, 0.4f, 0.8f), day);
            var horizon = Color.Lerp(new Color(0.07f, 0.1f, 0.2f), new Color(0.66f, 0.82f, 0.96f), day);
            top = Color.Lerp(top, new Color(0.22f, 0.24f, 0.46f), gold * 0.75f);
            horizon = Color.Lerp(horizon, new Color(1f, 0.56f, 0.3f), gold * 0.85f);
            if (look.weather == Weather.Heat) horizon = Color.Lerp(horizon, new Color(1f, 0.8f, 0.52f) * Mathf.Lerp(0.25f, 1f, day), 0.5f * a);
            // Céu fechado perde a cor; a chuva ainda escurece.
            var dull = look.weather == Weather.Storm ? 0.42f : look.weather == Weather.Rain ? 0.62f : 0.85f;
            top = Color.Lerp(top, Gray(horizon) * dull * 0.8f, dim);
            horizon = Color.Lerp(horizon, Gray(horizon) * dull, dim);
            var cloud = Color.Lerp(Color.Lerp(new Color(0.09f, 0.11f, 0.18f), Color.white, day), new Color(1f, 0.7f, 0.5f), gold * 0.5f);
            cloud = Color.Lerp(cloud, Gray(cloud) * dull, dim);
            top.a = horizon.a = cloud.a = 1f;

            Paint(top, horizon, Color.Lerp(horizon * 0.35f, new Color(0.12f, 0.12f, 0.13f), 0.5f), cloud, cover, Mathf.Clamp01(fog * 14f));
            Vector3 toSun = _north * (sunAt * Vector3.forward), toMoon = _north * new Vector3(-0.45f, 0.62f, 0.64f).normalized;
            _sky.SetVector("_SunDir", new Vector4(toSun.x, toSun.y, toSun.z, Mathf.InverseLerp(-6f, 0f, high)));
            _sky.SetVector("_MoonDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, 1f - day));
            _sky.SetColor("_SunColor", Color.Lerp(new Color(1f, 0.55f, 0.28f), new Color(1f, 0.95f, 0.85f), Mathf.InverseLerp(0f, 30f, high)));
            _sky.SetFloat("_Stars", 1f - day);

            // Uma luz só faz sol e lua; na troca as duas estão apagadas.
            var isDay = high > -1f;
            _sun.transform.rotation = Quaternion.LookRotation(-(isDay ? toSun : toMoon));
            _sun.color = isDay ? Color.Lerp(new Color(1f, 0.58f, 0.32f), look.weather == Weather.Heat ? new Color(1f, 0.87f, 0.68f) : new Color(1f, 0.96f, 0.9f), Mathf.InverseLerp(0f, 30f, high)) : new Color(0.6f, 0.72f, 1f);
            _sun.intensity = (isDay ? 1.15f * Mathf.InverseLerp(-1f, 14f, high) * (look.weather == Weather.Heat ? 1.2f : 1f) : 0.3f * Mathf.InverseLerp(-1f, -14f, high)) * (1f - dim * 0.9f);
            _sun.shadowStrength = 0.85f;

            // À noite sobra o bastante para ver o avatar, como num mundo bem iluminado.
            var least = new Color(0.1f, 0.12f, 0.19f);
            RenderSettings.ambientSkyColor = Max(Color.Lerp(top, horizon, 0.5f) * 0.95f, least);
            RenderSettings.ambientEquatorColor = Max(horizon * 0.72f, least * 0.85f);
            RenderSettings.ambientGroundColor = Max(horizon * 0.36f, least * 0.6f);
            RenderSettings.fog = fog > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fog;
            RenderSettings.fogColor = horizon;
            _gloom = Mathf.Max(0.5f, Gray(horizon).r);
            _sunPower = _sun.intensity;
            _up = RenderSettings.ambientSkyColor;
            _side = RenderSettings.ambientEquatorColor;
            _down = RenderSettings.ambientGroundColor;
            _mist = horizon;
        }

        private static Color Gray(Color c) { var g = c.grayscale; return new Color(g, g, g, 1f); }
        private static Color Max(Color a, Color b) => new Color(Mathf.Max(a.r, b.r), Mathf.Max(a.g, b.g), Mathf.Max(a.b, b.b));

        /// <summary>Gotas e flocos nascem em volta de quem olha e acabam no primeiro obstáculo: dentro do estúdio não chove.</summary>
        private void Fall(LabLook look, Vector3 eye, float dt) {
            var rain = !Studio.Painting && !Rest.Inside && look.mode == LabMode.Sky && Falls(look);
            var snow = !Studio.Painting && !Rest.Inside && look.mode == LabMode.Sky && look.weather == Weather.Snow;
            Splash(rain, eye, dt);
            if (!rain && !snow) {
                _owed = 0f;
                if (_rain.particleCount > 0) _rain.Clear();
                if (_snow.particleCount > 0) _snow.Clear();
                return;
            }
            (rain ? _snow : _rain).Clear();
            var blow = _north * new Vector3(0.28f, 0f, 0.96f) * look.wind;
            var speed = rain ? 9f : 1.3f;
            var v = Vector3.down * speed + blow * (rain ? 0.45f : 0.3f);
            const float above = 6f, wide = 7f;
            // Depois de um quadro muito longo não tenta recuperar o atraso de uma vez.
            var rate = (rain ? 2200f : 520f) * (look.weather == Weather.Storm ? Mathf.Lerp(0.6f, 1f, look.amount) : look.amount) * Share;
            _owed = Mathf.Min(_owed + rate * dt, 90f);
            // Ao ligar, o ar já começa cheio em vez de esperar a primeira gota descer.
            var starting = (rain ? _rain : _snow).particleCount == 0;
            if (starting) _owed = rate * (above + 4f) / speed;
            var tint = Color.Lerp(new Color(0.75f, 0.82f, 0.95f), Color.white, snow ? 1f : 0.2f) * _gloom;
            tint.a = rain ? 0.65f : 0.9f;
            for (; _owed >= 1f; _owed--) {
                var at = eye + new Vector3(UnityEngine.Random.Range(-wide, wide), above, UnityEngine.Random.Range(-wide, wide)) - blow * (rain ? 0.3f : 0.9f);
                var life = (above + 4f) / speed;
                if (Physics.Raycast(at, v, out var hit, v.magnitude * life, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) {
                    life = hit.distance / v.magnitude;
                    // Uma em cada três respinga onde bater.
                    if (rain && !starting && hit.normal.y > 0.5f && UnityEngine.Random.value < 0.34f) _hits.Add((_clock + life, hit.point));
                }
                if (starting) {
                    var passed = UnityEngine.Random.value * life;
                    at += v * passed;
                    life -= passed;
                }
                (rain ? _rain : _snow).Emit(new ParticleSystem.EmitParams {
                    position = at, velocity = v, startLifetime = life, startColor = tint, startSize = rain ? 0.02f : UnityEngine.Random.Range(0.03f, 0.07f)
                }, 1);
            }
        }

        /// <summary>A gota que chega ao chão se abre em três menores.</summary>
        private void Splash(bool rain, Vector3 eye, float dt) {
            _clock += dt;
            if (!rain) {
                _hits.Clear();
                if (_splash.particleCount > 0) _splash.Clear();
                return;
            }
            var tint = Color.Lerp(new Color(0.75f, 0.82f, 0.95f), Color.white, 0.4f) * _gloom;
            tint.a = 0.55f;
            for (var i = _hits.Count - 1; i >= 0; i--) {
                var (at, where) = _hits[i];
                if (at > _clock) continue;
                _hits[i] = _hits[_hits.Count - 1];
                _hits.RemoveAt(_hits.Count - 1);
                if (_clock - at > 0.1f) continue;
                for (var k = 0; k < 3; k++) {
                    var side = UnityEngine.Random.insideUnitCircle * 0.65f;
                    _splash.Emit(new ParticleSystem.EmitParams {
                        position = where + Vector3.up * 0.01f, velocity = new Vector3(side.x, UnityEngine.Random.Range(0.8f, 1.5f), side.y), startLifetime = UnityEngine.Random.Range(0.14f, 0.24f), startColor = tint, startSize = UnityEngine.Random.Range(0.010f, 0.022f)
                    }, 1);
                }
            }
        }

        private static float Share => Lab.Quality == LabQuality.High ? 1f : Lab.Quality == LabQuality.Balanced ? 0.6f : 0.3f;

        public void Dispose() {
            Camera.onPreCull -= Spare;
            _shots.Dispose();
            LabPast.Clear();
            Sleep(false);
            _before?.Restore();
            _before = null;
            if (_lens != null) Object.Destroy(_lens);
            Object.Destroy(_root.gameObject);
            if (_camera != null) _camera.clearFlags = _cleared;
            Object.Destroy(_bulb);
            Object.Destroy(_sky);
            Object.Destroy(_studio);
            Object.Destroy(_image);
            Skies.Release();
            Object.Destroy(_drop);
            Object.Destroy(_dot);
        }
    }

    /// <summary>Marca as luzes que são do Forge, para o laboratório não as apagar com as da cena.</summary>
    [AddComponentMenu("")]
    internal sealed class LabOwn : MonoBehaviour { }

    /// <summary>Efeitos na imagem de quem anda. O avatar, o espelho e a câmera de fotos não mudam.</summary>
    [AddComponentMenu("")]
    internal sealed class LabLens : MonoBehaviour {
        private int _steps = 5;
        private Camera _camera;
        private Material _material;
        private bool _deep, _wanted;
        private RoomLens _rooms;
        private float _fade = 1f, _bloom;

        /// <summary>A lente em uso, para a foto do estúdio sair igual à tela. Null: a foto não muda.</summary>
        internal static LabLens ForPhoto { get; private set; }

        private void Awake() {
            _camera = GetComponent<Camera>();
            _material = new Material(Shader.Find("Hidden/GodArtz/Forge/Lens"));
        }

        public void Use(LabLook look) {
            _steps = Lab.Quality == LabQuality.Light ? 3 : 5;
            var s = Studio.Inside ? Studio.Look : null;
            ForPhoto = s != null ? this : null;
            _wanted = look.HasLens || s != null;
            enabled = _wanted || _fade < 1f;
            _material.SetFloat("_Exposure", (look.useExposure ? Mathf.Pow(2f, look.exposure) : 1f) * (s != null ? Mathf.Pow(2f, s.bright) : 1f));
            _material.SetFloat("_Vignette", s?.vignette ?? 0f);
            _material.SetFloat("_Bars", s?.bars ?? 0f);
            _material.SetFloat("_Fade", _fade);
            _material.SetFloat("_Contrast", look.useContrast ? look.contrast : 1f);
            _material.SetFloat("_Saturation", look.useSaturation ? look.saturation : 1f);
            _bloom = (look.useBloom ? look.bloom : s?.bloom ?? 0f) / _steps * 2f;
            _material.SetFloat("_Bloom", _bloom);
            _material.SetFloat("_Heat", look.Shimmers && !Studio.Painting ? look.amount * 2f : 0f);
            _material.SetFloat("_Warm", 0f);
            _material.SetFloat("_Grain", 0f);
            if (Rest.Inside) _rooms ??= new RoomLens(_camera);
            else {
                _rooms?.Dispose();
                _rooms = null;
            }
            Measure(look.Shimmers || _rooms is { Deep: true });
        }

        /// <summary>Os filtros do quarto, que mudam com as barras e com a luz dele.</summary>
        public void Room() {
            if (_rooms == null) return;
            var t = Rest.Tone;
            _rooms.Use(t, Rest.Look.glass ? Rest.Look.blur * 0.016f : 0f, Rest.Haze);
            _material.SetFloat("_Exposure", Mathf.Pow(2f, t.bright) * Rest.Veil);
            _material.SetFloat("_Saturation", t.vivid);
            _material.SetFloat("_Vignette", t.edge * 0.8f);
            _material.SetFloat("_Warm", Mathf.Min(1f, t.warm + 0.5f * Rest.Sleep));
            _material.SetFloat("_Grain", t.grain);
            Measure(_rooms.Deep);
        }

        /// <summary>A distância de cada ponto só é pedida à câmera quando alguém a usa.</summary>
        private void Measure(bool deep) {
            if (_deep == deep) return;
            _deep = deep;
            if (_deep) _camera.depthTextureMode |= DepthTextureMode.Depth; else _camera.depthTextureMode &= ~DepthTextureMode.Depth;
        }

        /// <summary>O brilho sobe um pouco com a música. Zero é o normal.</summary>
        internal void Push(float more) => _material.SetFloat("_Bloom", _bloom * (1f + more));

        public void Tick(float dt) {
            if (_fade >= 1f) return;
            _fade = Mathf.Min(1f, _fade + Mathf.Min(dt, 0.05f) / 0.35f);
            _material.SetFloat("_Fade", _fade);
            if (_fade >= 1f) enabled = _wanted;
        }

        private void OnRenderImage(RenderTexture from, RenderTexture to) {
            var room = _rooms?.Paint(from);
            Grade(room != null ? room : from, to, _steps);
            if (room != null) RenderTexture.ReleaseTemporary(room);
        }

        /// <summary>O mesmo acabamento numa foto. O brilho cresce com ela, para a foto grande sair igual à prévia.</summary>
        internal void GradePhoto(RenderTexture from, RenderTexture to) {
            var heat = _material.GetFloat("_Heat");
            _material.SetFloat("_Heat", 0f);
            _material.SetFloat("_Fade", 1f);
            Grade(from, to, Mathf.Clamp(_steps + Mathf.RoundToInt(Mathf.Log(from.height / (float)Mathf.Max(1, Screen.height), 2f)), 2, 8));
            _material.SetFloat("_Heat", heat);
            _material.SetFloat("_Fade", _fade);
        }

        /// <summary>Só os cantos escuros e as barras: a tela da foto está no mapa e recebe o resto da lente junto com ele.</summary>
        internal void FramePhoto(RenderTexture from, RenderTexture to) {
            var names = Plain;
            for (var i = 0; i < names.Length; i++) {
                _kept[i] = _material.GetFloat(names[i]);
                _material.SetFloat(names[i], i < 4 ? 1f : 0f);
            }
            _material.SetTexture("_Glow", Texture2D.blackTexture);
            Graphics.Blit(from, to, _material, 3);
            for (var i = 0; i < names.Length; i++) _material.SetFloat(names[i], _kept[i]);
        }

        private static readonly string[] Plain = { "_Exposure", "_Contrast", "_Saturation", "_Fade", "_Bloom", "_Heat" };
        private readonly float[] _kept = new float[6];

        private void Grade(RenderTexture from, RenderTexture to, int steps) => Grade(_material, from, to, steps);

        /// <param name="paint">O da lente, já com os ajustes dela.</param>
        internal static void Grade(Material paint, RenderTexture from, RenderTexture to, int steps) {
            if (paint.GetFloat("_Bloom") <= 0f) {
                paint.SetTexture("_Glow", Texture2D.blackTexture);
                Graphics.Blit(from, to, paint, 3);
                return;
            }
            var chain = new RenderTexture[steps];
            var last = from;
            for (var i = 0; i < steps; i++) {
                chain[i] = RenderTexture.GetTemporary(Mathf.Max(2, from.width >> i + 1), Mathf.Max(2, from.height >> i + 1), 0, RenderTextureFormat.DefaultHDR);
                Graphics.Blit(last, chain[i], paint, i == 0 ? 0 : 1);
                last = chain[i];
            }
            for (var i = steps - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], paint, 2);
            paint.SetTexture("_Glow", chain[0]);
            Graphics.Blit(from, to, paint, 3);
            foreach (var t in chain) RenderTexture.ReleaseTemporary(t);
        }

        private void OnDestroy() {
            if (ForPhoto == this) ForPhoto = null;
            _rooms?.Dispose();
            Destroy(_material);
        }
    }
}
