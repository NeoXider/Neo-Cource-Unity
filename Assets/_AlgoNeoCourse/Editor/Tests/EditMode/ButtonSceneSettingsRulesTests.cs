using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NeoCource.Editor.Tests
{
    public class ButtonSceneSettingsRulesTests
    {
        private const string ClickRule = "- onclick: { object: AlgoRules_Button, target: AlgoRules_Target, method: Stop }";
        private const string SliderEventRule =
            "- event: { object: AlgoRules_Slider, type: Slider, name: onValueChanged, target: AlgoRules_Target, method: PlayDelayed }";
        private const string BuildRule = "- build_scene: \"DinoGame\"";
        private const string FirstBuildRule = "- build_scene: { name: DinoGame, first: true }";

        private readonly List<GameObject> created = new();
        private EditorBuildSettingsScene[] originalScenes;
        private bool changedScenes;
        private string eventPrefabFolder;

        [SetUp]
        public void SetUp()
        {
            originalScenes = EditorBuildSettings.scenes;
            changedScenes = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            created.Clear();
            if (changedScenes)
            {
                EditorBuildSettings.scenes = originalScenes;
            }

            if (!string.IsNullOrEmpty(eventPrefabFolder))
            {
                AssetDatabase.DeleteAsset(eventPrefabFolder);
                eventPrefabFolder = null;
            }
        }

        private GameObject Create(string name, params Type[] components)
        {
            GameObject go = new(name, components);
            created.Add(go);
            return go;
        }

        private Button CreateButton()
        {
            return Create("AlgoRules_Button", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
        }

        private Slider CreateSlider()
        {
            return Create("AlgoRules_Slider", typeof(RectTransform), typeof(Slider)).GetComponent<Slider>();
        }

        private void SetScenes(params EditorBuildSettingsScene[] scenes)
        {
            changedScenes = true;
            EditorBuildSettings.scenes = scenes;
        }

        private static string Block(params string[] rules)
        {
            return "rules:\n" + string.Join("\n", rules.Select(r => "  " + r));
        }

        [Test]
        public void OnClick_Resolves_An_Inactive_Button_By_Path()
        {
            GameObject panel = Create("AlgoRules_Panel");
            panel.SetActive(false);
            Button button = CreateButton();
            button.transform.SetParent(panel.transform, false);
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener(button.onClick, target.Stop);

            string raw = Block(ClickRule.Replace("object: AlgoRules_Button", "object: AlgoRules_Panel/AlgoRules_Button"));
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(button.gameObject.activeInHierarchy);
            Assert.IsTrue(result.ok, result.hint);
            StringAssert.Contains("вызывает <b>AlgoRules_Target → Stop()", result.rule.Describe());
        }

        [TestCase("AlgoRules_Target", "Play")]
        [TestCase("AlgoRules_OtherTarget", "Stop")]
        public void OnClick_Rejects_A_Wrong_Method_Or_Target(string name, string method)
        {
            Button button = CreateButton();
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener(button.onClick, target.Stop);

            string raw = Block($"- onclick: {{ object: AlgoRules_Button, target: {name}, method: {method} }}");
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(result.ok);
            Assert.AreEqual($"в On Click нет {name} → {method}(); сейчас: AlgoRules_Target → Stop()", result.hint);
        }

        [Test]
        public void OnClick_Explains_Missing_Object_Button_Or_Listeners()
        {
            string raw = Block(ClickRule);
            Assert.AreEqual("объекта с таким именем на сцене нет", AlgoNeoYamlChecker.EvaluateRules(raw).Single().hint);

            GameObject go = Create("AlgoRules_Button", typeof(RectTransform));
            Assert.AreEqual("у объекта нет компонента Button", AlgoNeoYamlChecker.EvaluateRules(raw).Single().hint);

            Button button = go.AddComponent<Button>();
            button.onClick.AddListener(() => { });
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(result.ok);
            Assert.AreEqual("в On Click нет ни одного действия", result.hint);
        }

        [Test]
        public void OnClick_Rejects_A_Disabled_Listener()
        {
            Button button = CreateButton();
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener(button.onClick, target.Stop);
            button.onClick.SetPersistentListenerState(0, UnityEventCallState.Off);

            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(Block(ClickRule)).Single();
            Assert.IsFalse(result.ok);
            StringAssert.Contains("AlgoRules_Target → Stop() (выкл.)", result.hint);
        }

        [Test]
        public void OnClick_Checks_Two_Persistent_Calls_On_One_Button()
        {
            Button button = CreateButton();
            AudioSource component = Create("AlgoRules_Target").AddComponent<AudioSource>();
            GameObject other = Create("AlgoRules_OtherTarget");
            UnityEventTools.AddPersistentListener(button.onClick, component.Stop);
            UnityEventTools.AddBoolPersistentListener(button.onClick, other.SetActive, true);

            string raw = Block(ClickRule,
                "- onclick: { object: AlgoRules_Button, target: AlgoRules_OtherTarget, method: SetActive }");
            List<CheckRuleResult> results = AlgoNeoYamlChecker.EvaluateRules(raw);
            Assert.AreEqual(2, results.Count);
            Assert.IsTrue(results.All(r => r.ok), string.Join("\n", results.Select(r => r.hint)));
        }

        [Test]
        public void OnClick_Hint_Lists_At_Most_Three_Calls()
        {
            Button button = CreateButton();
            for (int i = 1; i <= 4; i++)
            {
                GameObject target = Create("AlgoRules_Listener" + i);
                UnityEventTools.AddBoolPersistentListener(button.onClick, target.SetActive, true);
            }

            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(Block(ClickRule)).Single();
            StringAssert.Contains("AlgoRules_Listener3 → SetActive(), …", result.hint);
            StringAssert.DoesNotContain("AlgoRules_Listener4", result.hint);
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(Block(
                "- onclick: { object: AlgoRules_Button, target: AlgoRules_Listener4, method: SetActive }")).ok);
        }

        [Test]
        public void Event_Matches_A_Dynamic_Slider_Listener()
        {
            Slider slider = CreateSlider();
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener<float>(slider.onValueChanged, target.PlayDelayed);

            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(Block(SliderEventRule)).Single();
            Assert.IsTrue(result.ok, result.hint);
            Assert.AreEqual("У объекта <b>AlgoRules_Slider</b> событие <b>Slider.onValueChanged</b> вызывает " +
                            "<b>AlgoRules_Target → PlayDelayed()</b>", result.rule.Describe());
        }

        [TestCase("AlgoRules_Target", "Stop")]
        [TestCase("AlgoRules_OtherTarget", "PlayDelayed")]
        public void Event_Lists_Current_Listeners_On_Mismatch(string targetName, string method)
        {
            Slider slider = CreateSlider();
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener<float>(slider.onValueChanged, target.PlayDelayed);

            string rule = SliderEventRule.Replace("target: AlgoRules_Target", $"target: {targetName}")
                .Replace("method: PlayDelayed", $"method: {method}");
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(Block(rule)).Single();
            Assert.IsFalse(result.ok);
            Assert.AreEqual($"в событии onValueChanged нет {targetName} → {method}(); сейчас: " +
                            "AlgoRules_Target → PlayDelayed()", result.hint);
        }

        [Test]
        public void Event_Explains_Empty_Null_And_NonEvent_Members()
        {
            Slider slider = CreateSlider();
            slider.onValueChanged.AddListener(_ => { });
            CheckRuleResult empty = AlgoNeoYamlChecker.EvaluateRules(Block(SliderEventRule)).Single();
            Assert.IsFalse(empty.ok);
            Assert.AreEqual("в событии onValueChanged нет ни одного действия", empty.hint);

            slider.onValueChanged = null;
            CheckRuleResult missing = AlgoNeoYamlChecker.EvaluateRules(Block(SliderEventRule)).Single();
            Assert.IsFalse(missing.ok);
            Assert.AreEqual("событие onValueChanged пустое (null)", missing.hint);

            string rule = SliderEventRule.Replace("name: onValueChanged", "name: value");
            CheckRuleResult nonEvent = AlgoNeoYamlChecker.EvaluateRules(Block(rule)).Single();
            Assert.IsFalse(nonEvent.ok);
            Assert.AreEqual("value — не событие UnityEvent", nonEvent.hint);
        }

        [Test]
        public void Event_Resolves_An_Inactive_Toggle_By_Path()
        {
            GameObject parent = Create("AlgoRules_EventParent");
            parent.SetActive(false);
            GameObject child = Create("AlgoRules_EventChild", typeof(RectTransform), typeof(Toggle));
            child.transform.SetParent(parent.transform, false);
            GameObject target = Create("AlgoRules_Target");
            UnityEventTools.AddPersistentListener<bool>(child.GetComponent<Toggle>().onValueChanged, target.SetActive);

            string raw = Block("- event:", "    object: AlgoRules_EventParent/AlgoRules_EventChild",
                "    type: Toggle", "    name: onValueChanged", "    target: AlgoRules_Target", "    method: SetActive");
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(child.activeInHierarchy);
            Assert.IsTrue(result.ok, result.hint);
        }

        [TestCase(UnityEventCallState.RuntimeOnly, true)]
        [TestCase(UnityEventCallState.Off, false)]
        public void Event_Agrees_With_OnClick(UnityEventCallState state, bool expected)
        {
            Button button = CreateButton();
            AudioSource target = Create("AlgoRules_Target").AddComponent<AudioSource>();
            UnityEventTools.AddPersistentListener(button.onClick, target.Stop);
            button.onClick.SetPersistentListenerState(0, state);

            string rule = "- event: { object: AlgoRules_Button, type: Button, name: onClick, " +
                          "target: AlgoRules_Target, method: Stop }";
            CheckRuleResult onClick = AlgoNeoYamlChecker.EvaluateRules(Block(ClickRule)).Single();
            CheckRuleResult onEvent = AlgoNeoYamlChecker.EvaluateRules(Block(rule)).Single();
            Assert.AreEqual(expected, onClick.ok, onClick.hint);
            Assert.AreEqual(onClick.ok, onEvent.ok, onEvent.hint);
        }

        [Test]
        public void Event_Reads_A_Prefab_Listener_Targeting_Its_Child()
        {
            eventPrefabFolder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "__TestTemp"));
            Assert.IsNotEmpty(eventPrefabFolder);
            Button button = Create("AlgoRules_EventPrefab", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            GameObject target = Create("AlgoRules_PrefabTarget");
            target.transform.SetParent(button.transform, false);
            UnityEventTools.AddBoolPersistentListener(button.onClick, target.SetActive, true);

            string path = eventPrefabFolder + "/AlgoRules_EventPrefab.prefab";
            Assert.IsNotNull(PrefabUtility.SaveAsPrefabAsset(button.gameObject, path));
            Object.DestroyImmediate(button.gameObject);

            string rule = "- event: { prefab: AlgoRules_EventPrefab, type: Button, name: onClick, " +
                          "target: AlgoRules_PrefabTarget, method: SetActive }";
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(Block(rule)).Single();
            Assert.IsTrue(result.ok, result.hint);
            Assert.AreEqual("У префаба <b>AlgoRules_EventPrefab</b> событие <b>Button.onClick</b> вызывает " +
                            "<b>AlgoRules_PrefabTarget → SetActive()</b>", result.rule.Describe());
        }

        [TestCase("type: Slider, name: onValueChanged, target: Y, method: Stop", "не указано, где смотреть")]
        [TestCase("object: X, name: onValueChanged, target: Y, method: Stop", "не указан type")]
        [TestCase("object: X, type: Slider, target: Y, method: Stop", "не указан name")]
        [TestCase("object: X, type: Slider, name: onValueChanged, method: Stop", "не указан target")]
        [TestCase("object: X, type: Slider, name: onValueChanged, target: Y", "не указан method")]
        [TestCase("object: X, prefab: X, type: Slider, name: onValueChanged, target: Y, method: Stop",
            "укажите что-то одно: object (объект сцены) или prefab")]
        [TestCase("object: X, type: Slider, name: onValueChanged, target: Y, method: Stop, extra: true",
            "непонятный параметр «extra»")]
        [TestCase("object: X, type: Slider, name: onValueChanged, target: Y, method: Stop, type: Toggle",
            "непонятный параметр «type»")]
        public void Event_Reports_Parameter_Errors(string parameters, string problem)
        {
            CheckRule parsed = AlgoNeoYamlChecker.ParseRules(Block($"- event: {{ {parameters} }}")).Single();
            Assert.AreEqual(CheckRuleKind.Event, parsed.kind);
            StringAssert.Contains(problem, parsed.problem);
        }

        [TestCase("extra: true", "extra")]
        [TestCase("type: Toggle", "type")]
        public void Event_Rejects_Unknown_And_Repeated_Multiline_Parameters(string parameter, string key)
        {
            string raw = Block("- event:", "    object: X", "    type: Slider", "    " + parameter,
                "    name: onValueChanged", "    target: Y", "    method: Stop");
            CheckRule parsed = AlgoNeoYamlChecker.ParseRules(raw).Single();
            Assert.AreEqual(CheckRuleKind.Event, parsed.kind);
            Assert.AreEqual($"непонятный параметр «{key}»", parsed.problem);
        }

        [Test]
        public void Event_Optional_Mismatch_Gives_A_Remark()
        {
            CreateSlider();
            string inline = SliderEventRule.Replace(" }", ", optional: true }");
            string raw = Block(inline, "- event:", "    object: AlgoRules_Slider", "    type: Slider",
                "    name: onValueChanged", "    target: AlgoRules_Target", "    method: PlayDelayed", "    optional: true");
            List<CheckRuleResult> results = AlgoNeoYamlChecker.EvaluateRules(raw);
            Assert.AreEqual(2, results.Count);
            Assert.IsTrue(results.All(r => !r.ok && r.rule.problem == null && r.rule.optional));
            Assert.AreEqual(results[0].rule.ToLogLine(), results[1].rule.ToLogLine());
            Assert.AreEqual(CheckVerdict.PassedWithRemarks, AlgoNeoYamlChecker.GetVerdict(results));
        }

        [Test]
        public void BuildScene_Requires_A_Listed_And_Enabled_Scene()
        {
            string raw = Block(BuildRule);
            SetScenes();
            CheckRuleResult missing = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(missing.ok);
            Assert.AreEqual("сцены нет в списке Scene List", missing.hint);

            SetScenes(new EditorBuildSettingsScene("Assets/AlgoRules_Scenes/DinoGame.unity", false));
            CheckRuleResult disabled = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(disabled.ok);
            Assert.AreEqual("сцена в списке, но галочка снята", disabled.hint);

            SetScenes(new EditorBuildSettingsScene("Assets/AlgoRules_Scenes/DinoGame.unity", true));
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(raw).ok);
        }

        [Test]
        public void BuildScene_First_Ignores_Disabled_Scenes()
        {
            SetScenes(
                new EditorBuildSettingsScene("Assets/AlgoRules_Scenes/Disabled.unity", false),
                new EditorBuildSettingsScene("Assets/AlgoRules_Scenes/SampleScene.unity", true),
                new EditorBuildSettingsScene("Assets/AlgoRules_Scenes/DinoGame.unity", true));

            string raw = Block(FirstBuildRule);
            CheckRuleResult result = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(result.ok);
            Assert.AreEqual("первой включена сцена SampleScene", result.hint);
            StringAssert.EndsWith("и стоит первой", result.rule.Describe());
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(raw.Replace("DinoGame", "SampleScene")).ok);
        }

        [Test]
        public void PlayerSetting_Compares_Current_Width()
        {
            int width = PlayerSettings.defaultScreenWidth;
            string raw = Block(FormattableString.Invariant(
                $"- player_setting: {{ name: DEFAULTSCREENWIDTH, equals: {width} }}"));
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(raw).ok);
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(Block(FormattableString.Invariant(
                $"- player_setting: {{ name: defaultScreenWidth, equals: {width + 0.005} }}"))).ok);

            raw = Block(FormattableString.Invariant(
                $"- player_setting: {{ name: defaultScreenWidth, equals: {width + 1} }}"));
            CheckRuleResult wrong = AlgoNeoYamlChecker.EvaluateRules(raw).Single();
            Assert.IsFalse(wrong.ok);
            Assert.AreEqual($"сейчас {width}, в уроке {width + 1}", wrong.hint);
        }

        [Test]
        public void PlayerSetting_Reads_Enum_Bool_And_Dotted_Path()
        {
            string mode = PlayerSettings.fullScreenMode.ToString().ToLowerInvariant();
            string raw = Block($"- player_setting: {{ name: fullScreenMode, equals: {mode} }}",
                $"- player_setting: {{ name: resizableWindow, equals: {PlayerSettings.resizableWindow} }}",
                FormattableString.Invariant(
                    $"- player_setting: {{ name: productName.Length, equals: {PlayerSettings.productName.Length} }}"));
            Assert.IsTrue(AlgoNeoYamlChecker.Evaluate(raw).ok);
        }

        [Test]
        public void PlayerSetting_Unknown_Name_Is_A_Rule_Problem()
        {
            List<CheckRuleResult> results = AlgoNeoYamlChecker.EvaluateRules(Block(
                "- player_setting: { name: algoRulesNoSuchSetting, equals: 1, optional: true }"));
            CheckRuleResult result = results.Single();
            StringAssert.Contains("у PlayerSettings нет поля или свойства «algoRulesNoSuchSetting»", result.rule.problem);
            Assert.AreEqual(result.rule.problem, result.hint);
            Assert.AreEqual(CheckVerdict.Failed, AlgoNeoYamlChecker.GetVerdict(results));
        }

        [TestCase("- onclick: { target: X, method: Stop }", "object")]
        [TestCase("- onclick: { object: X, method: Stop }", "target")]
        [TestCase("- onclick: { object: X, target: Y }", "method")]
        [TestCase("- onclick: { object: X, target: Y, method: Stop, prefab: X }", "непонятный параметр «prefab»")]
        [TestCase("- onclick: { object: X, target: Y, method: Stop, method: Play }", "непонятный параметр «method»")]
        [TestCase("- build_scene: { first: true }", "не указано имя сцены")]
        [TestCase("- build_scene: { name: X, first: maybe }", "пишите true или false")]
        [TestCase("- build_scene: { name: X, extra: true }", "непонятный параметр «extra»")]
        [TestCase("- build_scene: { name: X, name: Y }", "непонятный параметр «name»")]
        [TestCase("- player_setting: { equals: 1 }", "name")]
        [TestCase("- player_setting: { name: defaultScreenWidth }", "equals")]
        [TestCase("- player_setting: { name: defaultScreenWidth, equals: 1, count: 1 }", "непонятный параметр «count»")]
        [TestCase("- player_setting: { name: defaultScreenWidth, equals: 1, equals: 2 }", "непонятный параметр «equals»")]
        public void New_Rules_Report_Parameter_Errors(string rule, string problem)
        {
            CheckRule parsed = AlgoNeoYamlChecker.ParseRules(Block(rule)).Single();
            Assert.AreNotEqual(CheckRuleKind.Unknown, parsed.kind);
            StringAssert.Contains(problem, parsed.problem);
        }

        [Test]
        public void New_Rules_Parse_Inline_And_Multiline_Parameters()
        {
            string inline = Block(
                "- onclick: { object: X, target: Y, method: Stop, optional: true }",
                "- build_scene: { name: DinoGame, first: true, optional: true }",
                "- player_setting: { name: fullScreenMode, equals: Windowed, optional: true }");
            string multiline = Block(
                "- onclick:", "    object: X", "    target: Y", "    method: Stop", "    optional: true",
                "- build_scene:", "    name: DinoGame", "    first: true", "    optional: true",
                "- player_setting:", "    name: fullScreenMode", "    equals: Windowed", "    optional: true");
            List<CheckRule> first = AlgoNeoYamlChecker.ParseRules(inline);
            List<CheckRule> second = AlgoNeoYamlChecker.ParseRules(multiline);
            CollectionAssert.AreEqual(new[] { CheckRuleKind.OnClick, CheckRuleKind.BuildScene, CheckRuleKind.PlayerSetting },
                first.Select(r => r.kind));
            CollectionAssert.AreEqual(first.Select(r => r.ToLogLine()), second.Select(r => r.ToLogLine()));
            CollectionAssert.AreEqual(first.Select(r => r.Describe()), second.Select(r => r.Describe()));
            Assert.IsTrue(first.Concat(second).All(r => r.problem == null && r.optional));
            Assert.IsTrue(first[1].first && second[1].first);
        }

        [Test]
        public void New_Optional_Rules_Give_Remarks_On_Mismatch()
        {
            string raw = Block(
                "- onclick: { object: AlgoRules_MissingButton, target: X, method: Stop, optional: true }",
                "- build_scene: AlgoRules_MissingScene", "    optional: true",
                "- player_setting: { name: defaultScreenWidth, equals: -1, optional: true }");
            List<CheckRuleResult> results = AlgoNeoYamlChecker.EvaluateRules(raw);
            Assert.AreEqual(3, results.Count);
            Assert.IsTrue(results.All(r => !r.ok && r.rule.problem == null && r.rule.optional));
            Assert.AreEqual(CheckVerdict.PassedWithRemarks, AlgoNeoYamlChecker.GetVerdict(results));
        }
    }
}
