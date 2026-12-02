using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BusJam.Core.Data;
using BusJam.Core.Model;
using BusJam.Game.Config;
using BusJam.Game.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BusJam.Game.LevelEditor
{
    /// <summary>
    /// Level Editor scene (runtime tool, drawn with IMGUI).
    ///  - add new levels, update existing ones, edit the time limit
    ///  - paint the grid (left click = brush, right click = erase), edit the bus order
    ///  - validate (color counts, walled-in passengers) and prove solvability with the solver
    ///  - generate random solvable levels, and test-play the current level
    /// Uses the same Core classes as the game, so editor and game can never disagree on rules.
    /// </summary>
    public sealed class LevelEditorController : MonoBehaviour
    {
        private const int MinSize = 2;
        private const int MaxSize = 10;
        private const float PanelWidth = 340f;
        private const float MaxCellSize = 56f;
        private const float MaxCellSizeLarge = 120f;
        private const float MinSideGridWidth = 260f;

        [Tooltip("Same config asset the game uses (passenger colours).")]
        [SerializeField] private GameConfig config;

        [Header("UI scale (like a Canvas Scaler set to Scale With Screen Size)")]
        [Tooltip("Screen size the panels are designed for. The whole editor UI grows and shrinks with the screen.")]
        [SerializeField] private Vector2 referenceResolution = new Vector2(450f, 800f);
        [Tooltip("0 = follow the width, 1 = follow the height, 0.5 = in between (same as Canvas Scaler's Match).")]
        [Range(0f, 1f)] [SerializeField] private float matchWidthOrHeight = 0.5f;

        private LevelRepository _repository;
        private PassengerTypeCatalog _catalog;
        private List<char> _colorCodes;

        private int _index;
        private LevelData _level;
        private bool _dirty;
        private char _brush = 'R';
        private bool _brushIsTrait;      // false: paints cells (colour / wall / empty); true: paints traits
        private int _iceMoves = 3;
        private string _timeText = "60";
        private string _status = string.Empty;
        private ValidationResult _validation;
        private Vector2 _scroll;
        private Vector2 _overlayScroll;
        private bool _gridOpen;          // large grid panel over the whole screen

        private int _generatorColors = 3;
        private int _generatorObstacles = 2;
        private string _generatorSeed = "1";

        private GUIStyle _header;
        private GUIStyle _cellLabel;

        private void Awake()
        {
            var cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);

            if (config == null)
            {
                Debug.LogError("[BusJam] LevelEditorController has no GameConfig assigned. Run 'Bus Jam > Setup Project'.", this);
                enabled = false;
                return;
            }

            _catalog = config.BuildCatalog();
            _colorCodes = _catalog.Codes.ToList();
            _brush = _colorCodes.Count > 0 ? _colorCodes[0] : 'R';

            _repository = new LevelRepository();
            _repository.Load();
            if (_repository.Count == 0) _repository.Add(LevelData.CreateEmpty(5, 5));

            Select(Mathf.Clamp(LevelEditorBridge.LastEditedIndex, 0, _repository.Count - 1));
        }

        // ------------------------------------------------------------------ state

        private void Select(int index)
        {
            _index = Mathf.Clamp(index, 0, _repository.Count - 1);
            _level = _repository.Get(_index).Clone();
            _level.Normalize();
            _timeText = _level.timeLimit.ToString(CultureInfo.InvariantCulture);
            _dirty = false;
            LevelEditorBridge.LastEditedIndex = _index;
            Revalidate();
        }

        private void MarkDirty()
        {
            _dirty = true;
            Revalidate();
        }

        private void Revalidate() => _validation = LevelValidator.Validate(_level, _catalog);

        private bool Save()
        {
            Revalidate();
            if (!_validation.IsValid)
            {
                _status = "Cannot save: fix the errors first.";
                return false;
            }

            _repository.Save(_index, _level);
            _dirty = false;
            _status = $"Level {_index + 1} saved.";
            return true;
        }

        // ------------------------------------------------------------------ GUI

        // Same formula as CanvasScaler (Scale With Screen Size): blends the width and height ratios
        // logarithmically, so the panels keep their proportions on any screen.
        private float UiScale()
        {
            float w = Mathf.Max(1f, referenceResolution.x), h = Mathf.Max(1f, referenceResolution.y);
            float logW = Mathf.Log(Screen.width / w, 2f);
            float logH = Mathf.Log(Screen.height / h, 2f);
            return Mathf.Max(0.25f, Mathf.Pow(2f, Mathf.Lerp(logW, logH, matchWidthOrHeight)));
        }

        private void OnGUI()
        {
            EnsureStyles();

            float scale = UiScale();
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            if (_gridOpen)
            {
                DrawGridPanel(width, height);
                return;
            }

            // Small preview next to the panel when there is room (landscape); the big grid opens as a panel.
            // Otherwise (portrait) the panel takes the whole width, so no empty strip is left on the right.
            float sideWidth = width - PanelWidth - 50f;
            bool sideGrid = sideWidth >= MinSideGridWidth;
            float panelWidth = sideGrid ? PanelWidth : Mathf.Max(PanelWidth, width - 20f);

            GUILayout.BeginArea(new Rect(10f, 10f, panelWidth, height - 20f), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            DrawPanel();
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (sideGrid)
                DrawGrid(new Rect(PanelWidth + 30f, 20f, sideWidth, height - 40f), MaxCellSize);
        }

        /// <summary>Full-screen grid panel: big cells, the brushes underneath and a Close button.</summary>
        private void DrawGridPanel(float width, float height)
        {
            var frame = new Rect(10f, 10f, width - 20f, height - 20f);
            GUI.Box(frame, GUIContent.none);

            // Top bar
            GUI.Label(new Rect(frame.x + 10f, frame.y + 8f, frame.width - 130f, 28f),
                $"Level {_index + 1} grid{(_dirty ? "  (unsaved)" : "")}", _header);
            if (GUI.Button(new Rect(frame.xMax - 110f, frame.y + 8f, 100f, 30f), "Close")) _gridOpen = false;

            // Brushes at the bottom so the grid can be painted without closing the panel
            const float toolsHeight = 230f;
            var tools = new Rect(frame.x + 10f, frame.yMax - toolsHeight - 10f, frame.width - 20f, toolsHeight);
            GUILayout.BeginArea(tools);
            _overlayScroll = GUILayout.BeginScrollView(_overlayScroll);
            DrawBrushes();
            DrawTraitBrushes();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save")) Save();
            if (GUILayout.Button("Close")) _gridOpen = false;
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            var gridArea = new Rect(frame.x + 10f, frame.y + 44f, frame.width - 20f, tools.y - frame.y - 54f);
            DrawGrid(gridArea, MaxCellSizeLarge);
        }

        private void DrawPanel()
        {
            GUILayout.Label("LEVEL EDITOR", _header);

            // Level selection / file operations
            GUILayout.BeginHorizontal();
            GUI.enabled = _index > 0;
            if (GUILayout.Button("<", GUILayout.Width(40))) Select(_index - 1);
            GUI.enabled = true;
            GUILayout.Label($"Level {_index + 1} / {_repository.Count}{(_dirty ? "  (unsaved)" : "")}", GUILayout.ExpandWidth(true));
            GUI.enabled = _index < _repository.Count - 1;
            if (GUILayout.Button(">", GUILayout.Width(40))) Select(_index + 1);
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New level"))
            {
                int index = _repository.Add(LevelData.CreateEmpty(5, 5));
                Select(index);
                _status = $"Level {index + 1} created.";
            }
            if (GUILayout.Button("Duplicate"))
            {
                int index = _repository.Add(_level.Clone());
                Select(index);
                _status = $"Copied into level {index + 1}.";
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save")) Save();
            GUI.enabled = _dirty;
            if (GUILayout.Button("Revert")) { Select(_index); _status = "Changes reverted."; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Open grid panel", GUILayout.Height(34))) _gridOpen = true;

            GUILayout.Space(8);
            DrawSizeControls();
            DrawTimeControls();

            GUILayout.Space(8);
            DrawBrushes();
            DrawTraitBrushes();

            GUILayout.Space(8);
            DrawBusControls();

            GUILayout.Space(8);
            DrawValidation();

            GUILayout.Space(8);
            DrawGenerator();

            GUILayout.Space(8);
            if (GUILayout.Button("Save & Test Play", GUILayout.Height(34))) TestPlay();

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6);
                GUILayout.Label(_status);
            }
        }

        private void DrawSizeControls()
        {
            GUILayout.Label("Grid size");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Width: {_level.width}", GUILayout.Width(90));
            if (GUILayout.Button("-") && _level.width > MinSize) { _level.Resize(_level.width - 1, _level.height); MarkDirty(); }
            if (GUILayout.Button("+") && _level.width < MaxSize) { _level.Resize(_level.width + 1, _level.height); MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Height: {_level.height}", GUILayout.Width(90));
            if (GUILayout.Button("-") && _level.height > MinSize) { _level.Resize(_level.width, _level.height - 1); MarkDirty(); }
            if (GUILayout.Button("+") && _level.height < MaxSize) { _level.Resize(_level.width, _level.height + 1); MarkDirty(); }
            GUILayout.EndHorizontal();
        }

        private void DrawTimeControls()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Time (s):", GUILayout.Width(90));
            string text = GUILayout.TextField(_timeText, GUILayout.Width(60));
            if (text != _timeText)
            {
                _timeText = text;
                if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float t) && t > 0f)
                {
                    _level.timeLimit = t;
                    MarkDirty();
                }
            }
            if (GUILayout.Button("-5")) SetTime(_level.timeLimit - 5f);
            if (GUILayout.Button("+5")) SetTime(_level.timeLimit + 5f);
            GUILayout.EndHorizontal();
        }

        private void SetTime(float value)
        {
            _level.timeLimit = Mathf.Max(5f, value);
            _timeText = _level.timeLimit.ToString(CultureInfo.InvariantCulture);
            MarkDirty();
        }

        private void DrawBrushes()
        {
            GUILayout.Label("Cell brush (left click paints, right click erases)");
            GUILayout.BeginHorizontal();
            BrushButton(LevelData.EmptyCell, "Empty", new Color(0.8f, 0.8f, 0.8f));
            BrushButton(LevelData.ObstacleCell, "Wall", new Color(0.35f, 0.35f, 0.4f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            int column = 0;
            foreach (char code in _colorCodes)
            {
                BrushButton(code, code.ToString(), config.GetColor(code));
                if (++column % 6 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
            }
            GUILayout.EndHorizontal();
        }

        private void BrushButton(char code, string label, Color color)
        {
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = color;
            string text = !_brushIsTrait && _brush == code ? $"[{label}]" : label;
            if (GUILayout.Button(text, GUILayout.Height(28)))
            {
                _brush = code;
                _brushIsTrait = false;
            }
            GUI.backgroundColor = previous;
        }

        /// <summary>Trait brushes paint the "modifiers" layer on passenger cells (see PassengerTraits).</summary>
        private void DrawTraitBrushes()
        {
            GUILayout.Label("Passenger traits (paint on passengers)");

            // One button per registered trait, so a new trait shows up here without editing the editor.
            // Ice has nine codes (1-9) and gets its own row with -/+.
            int column = 0;
            GUILayout.BeginHorizontal();
            TraitButton(LevelData.NoModifier, "None");
            column++;
            foreach (var trait in PassengerTraits.All)
            {
                if (trait.Code == LevelData.NoModifier || trait is IceTrait) continue;
                if (column == 3)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    column = 0;
                }
                TraitButton(trait.Code, $"{trait.DisplayName} {trait.Code}");
                column++;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            char iceCode = (char)('0' + _iceMoves);
            TraitButton(iceCode, $"Ice {_iceMoves}");
            if (GUILayout.Button("-", GUILayout.Width(28)) && _iceMoves > 1) SelectIce(_iceMoves - 1);
            if (GUILayout.Button("+", GUILayout.Width(28)) && _iceMoves < 9) SelectIce(_iceMoves + 1);
            GUILayout.EndHorizontal();
        }

        private void SelectIce(int moves)
        {
            bool wasIce = _brushIsTrait && char.IsDigit(_brush);
            _iceMoves = moves;
            if (wasIce) _brush = (char)('0' + moves);
        }

        private void TraitButton(char code, string label)
        {
            string text = _brushIsTrait && _brush == code ? $"[{label}]" : label;
            if (GUILayout.Button(text, GUILayout.Height(26)))
            {
                _brush = code;
                _brushIsTrait = true;
            }
        }

        private void DrawBusControls()
        {
            GUILayout.Label($"Buses in arrival order ({_level.buses.Length})");

            GUILayout.BeginHorizontal();
            int column = 0;
            int removeIndex = -1;
            for (int i = 0; i < _level.buses.Length; i++)
            {
                var previous = GUI.backgroundColor;
                char code = _level.buses[i];
                BusTags.Parse(code, out char busColor, out char busTag);
                GUI.backgroundColor = config.GetColor(busColor);
                string busText = busTag == BusTags.Reserved ? $"{busColor}·R" : busColor.ToString();
                if (GUILayout.Button(busText, GUILayout.Width(busTag == BusTags.Reserved ? 46 : 34), GUILayout.Height(24))) removeIndex = i;
                GUI.backgroundColor = previous;

                if (++column % 8 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
            }
            GUILayout.EndHorizontal();

            if (removeIndex >= 0)
            {
                // Applied after the loop so the IMGUI layout stays consistent within the event.
                _level.buses = _level.buses.Remove(removeIndex, 1);
                MarkDirty();
            }
            GUILayout.Label("(click a bus to remove it)");

            GUILayout.BeginHorizontal();
            GUI.enabled = !_brushIsTrait && LevelData.IsPassenger(_brush);
            if (GUILayout.Button($"Add {_brush} bus"))
            {
                _level.buses += _brush;
                MarkDirty();
            }
            if (GUILayout.Button($"Add reserved {_brush}"))
            {
                _level.buses += BusTags.Encode(_brush, BusTags.Reserved);
                MarkDirty();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto from grid"))
            {
                _level.buses = BuildBusesFromGrid(shuffle: false);
                MarkDirty();
            }
            if (GUILayout.Button("Shuffle"))
            {
                _level.buses = Shuffle(_level.buses);
                MarkDirty();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawValidation()
        {
            var previous = GUI.contentColor;
            if (_validation.IsValid)
            {
                GUI.contentColor = new Color(0.5f, 1f, 0.5f);
                GUILayout.Label("Valid level");
            }
            else
            {
                GUI.contentColor = new Color(1f, 0.55f, 0.5f);
                foreach (var error in _validation.Errors) GUILayout.Label("- " + error);
            }

            GUI.contentColor = new Color(1f, 0.9f, 0.5f);
            foreach (var warning in _validation.Warnings) GUILayout.Label("! " + warning);
            GUI.contentColor = previous;

            GUI.enabled = _validation.IsValid;
            if (GUILayout.Button("Check solvable"))
            {
                var result = LevelSolver.Solve(_level);
                _status = result.Solvable
                    ? $"Solvable in {result.Moves.Count} moves ({result.ExploredStates} states explored)."
                    : result.HitStateLimit
                        ? "Search limit reached: could not prove it either way."
                        : "NOT solvable: every move order fills the waiting area.";
            }
            GUI.enabled = true;
        }

        private void DrawGenerator()
        {
            GUILayout.Label("Random solvable level (uses current size and time)");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Colors: {_generatorColors}", GUILayout.Width(90));
            if (GUILayout.Button("-") && _generatorColors > 1) _generatorColors--;
            if (GUILayout.Button("+") && _generatorColors < _colorCodes.Count) _generatorColors++;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Walls: {_generatorObstacles}", GUILayout.Width(90));
            if (GUILayout.Button("-") && _generatorObstacles > 0) _generatorObstacles--;
            if (GUILayout.Button("+") && _generatorObstacles < 12) _generatorObstacles++;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed:", GUILayout.Width(90));
            _generatorSeed = GUILayout.TextField(_generatorSeed, GUILayout.Width(60));
            if (GUILayout.Button("Generate")) Generate();
            GUILayout.EndHorizontal();
        }

        private void DrawGrid(Rect area, float maxCell)
        {
            float cell = Mathf.Min(maxCell, area.width / _level.width, (area.height - 40f) / _level.height);
            float gridWidth = cell * _level.width;
            var origin = new Vector2(area.x + (area.width - gridWidth) * 0.5f, area.y + 30f);

            GUI.Label(new Rect(origin.x, area.y, gridWidth, 24f), "EXIT  (top row)", _header);

            var e = Event.current;
            for (int y = 0; y < _level.height; y++)
            for (int x = 0; x < _level.width; x++)
            {
                var rect = new Rect(origin.x + x * cell + 1f, origin.y + y * cell + 1f, cell - 2f, cell - 2f);
                char value = _level.GetCell(x, y);

                var previous = GUI.color;
                GUI.color = CellColor(value);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = previous;
                char modifier = _level.GetModifier(x, y);
                if (LevelData.IsPassenger(value))
                {
                    string text = modifier == LevelData.NoModifier ? value.ToString() : $"{value}{modifier}";
                    GUI.Label(rect, text, _cellLabel);
                }

                bool paintEvent = (e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && rect.Contains(e.mousePosition);
                if (!paintEvent) continue;

                if (_brushIsTrait)
                {
                    // Traits only live on passengers; right click clears the trait.
                    char targetTrait = e.button == 1 ? LevelData.NoModifier : _brush;
                    if (LevelData.IsPassenger(value) && targetTrait != modifier)
                    {
                        _level.SetModifier(x, y, targetTrait);
                        MarkDirty();
                    }
                }
                else
                {
                    char target = e.button == 1 ? LevelData.EmptyCell : _brush;
                    if (target != value)
                    {
                        _level.SetCell(x, y, target);
                        MarkDirty();
                    }
                }
                e.Use();
            }
        }

        private Color CellColor(char value)
        {
            if (value == LevelData.EmptyCell) return new Color(0.82f, 0.84f, 0.88f);
            if (value == LevelData.ObstacleCell) return new Color(0.3f, 0.32f, 0.38f);
            return config.GetColor(value);
        }

        // ------------------------------------------------------------------ actions

        private void Generate()
        {
            int.TryParse(_generatorSeed, out int seed);
            var generated = LevelGenerator.Generate(new LevelGenerator.Settings
            {
                Width = _level.width,
                Height = _level.height,
                Obstacles = _generatorObstacles,
                FillRatio = 1f,
                TimeLimit = _level.timeLimit,
                Seed = seed,
                Colors = _colorCodes.Take(_generatorColors).ToArray()
            });

            if (generated == null)
            {
                _status = "Could not generate a solvable level with these settings. Try a bigger grid or fewer colors.";
                return;
            }

            _level = generated;
            _generatorSeed = (seed + 1).ToString();
            _status = $"Generated with seed {seed}. Remember to save.";
            MarkDirty();
        }

        private void TestPlay()
        {
            if (!Application.CanStreamedLevelBeLoaded(LevelEditorBridge.GameScene))
            {
                _status = "Game scene is not in Build Settings. Run menu: Bus Jam > Setup Scenes.";
                return;
            }

            if (_dirty && !Save()) return;

            LevelEditorBridge.RequestTestRun(_index);
            SceneManager.LoadScene(LevelEditorBridge.GameScene);
        }

        private string BuildBusesFromGrid(bool shuffle)
        {
            // Tagged passengers get tagged buses of their colour (as many as the bus kind's kept seats need);
            // the remaining buses of that colour are regular.
            var counts = _level.CountPassengersByBusKey();
            var totalByColor = new Dictionary<char, int>();
            var taggedBusesByColor = new Dictionary<char, int>();
            var buses = new List<char>();
            foreach (var pair in counts.OrderBy(p => p.Key))
            {
                BusTags.Parse(pair.Key, out char color, out char tag);
                totalByColor.TryGetValue(color, out int total);
                totalByColor[color] = total + pair.Value;
                if (tag == BusTags.Regular) continue;

                int taggedBuses = pair.Value / Mathf.Max(1, BusKinds.Resolve(tag).KeptSeats); // the kind decides
                for (int i = 0; i < taggedBuses; i++) buses.Add(pair.Key);
                taggedBusesByColor.TryGetValue(color, out int t);
                taggedBusesByColor[color] = t + taggedBuses;
            }
            foreach (var pair in totalByColor.OrderBy(p => p.Key))
            {
                taggedBusesByColor.TryGetValue(pair.Key, out int tagged);
                int regular = pair.Value / Bus.Capacity - tagged;
                for (int i = 0; i < regular; i++) buses.Add(pair.Key);
            }

            var result = new string(buses.ToArray());
            return shuffle ? Shuffle(result) : result;
        }

        private static string Shuffle(string value)
        {
            var chars = value.ToCharArray();
            for (int i = chars.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }
            return new string(chars);
        }

        private void EnsureStyles()
        {
            if (_header != null) return;

            _header = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _cellLabel = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _cellLabel.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
        }
    }
}
