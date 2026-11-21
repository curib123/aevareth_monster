using System;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CharacterKeyboardLayoutTests
    {
        private GameObject _owner;
        private Canvas _canvas;
        private Camera _camera;
        private RenderTexture _target;
        private ChoiceSelectionLayout _layout;
        private RectTransform _safe,_name,_age,_confirm,_nameLabel,_ageLabel,_error;

        [TearDown] public void TearDown()
        {if(_owner!=null)Object.DestroyImmediate(_owner);if(_target!=null)Object.DestroyImmediate(_target);}

        [TestCase(720,1280,.42f)]
        [TestCase(1080,1920,.48f)]
        [TestCase(1080,2400,.44f)]
        public void ActualFieldsLabelsAndContinueClearTheReportedKeyboard(int width,int height,float keyboardFraction)
        {
            Build(width,height);var display=new Vector2(width,height);var safe=new Rect(Vector2.zero,display);
            _name.GetComponent<InputField>().text="Starlight";_age.GetComponent<InputField>().text="24";
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,width,height*keyboardFraction),true,true,false);
            AssertForm(display,safe,height*keyboardFraction);
            Assert.That(_name.GetComponent<InputField>().textComponent.fontSize,Is.GreaterThanOrEqualTo(40));
            Assert.That(_name.GetComponent<InputField>().text,Is.EqualTo("Starlight"));
            Assert.That(_age.GetComponent<InputField>().text,Is.EqualTo("24"));
            Assert.That(_name.GetComponent<InputField>().characterLimit,Is.EqualTo(24));
            Assert.That(_age.GetComponent<InputField>().characterLimit,Is.EqualTo(3));
            Assert.That(_age.GetComponent<InputField>().characterValidation,Is.EqualTo(InputField.CharacterValidation.Integer));
            Assert.That(_age.GetComponent<InputField>().keyboardType,Is.EqualTo(TouchScreenKeyboardType.NumberPad));
        }

        [Test] public void CompactFormRespectsAsymmetricInsetsWithoutShrinkingControls()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(24,28,684,1212);
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,720,960),true,true,false);
            AssertForm(display,safe,960);
            Assert.That(ScreenBounds(_confirm,display).y,Is.EqualTo(ScreenBounds(_age,display).y).Within(.1f),"A short usable region puts Continue alongside the fields.");
        }

        [Test] public void AndroidEmptyAreaFallbackRequiresVisibleSoftwareKeyboardAndFocusedIdentityInput()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(Vector2.zero,display);
            Vector2 original=_confirm.anchoredPosition;
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,true,true);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original),"Hardware keyboard focus must not move the form.");
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,true,false,true);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original));
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,true,true,false);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original),"Do not invent an area on other platforms.");
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,true,true,true);
            AssertForm(display,safe,1280*.42f);
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,true,true);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original));
        }

        [Test] public void SavedCharacterSceneKeepsIdentityFieldsAboveAndroidKeyboard()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity");
            var cameraObject = new GameObject("Keyboard test camera", typeof(Camera));
            var target = new RenderTexture(1080, 2400, 0);
            try
            {
                var layout = Array.Find(scene.GetRootGameObjects(), root => root.GetComponentInChildren<ChoiceSelectionLayout>(true) != null)
                    .GetComponentInChildren<ChoiceSelectionLayout>(true);
                var canvas = layout.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = cameraObject.GetComponent<Camera>();
                canvas.worldCamera.targetTexture = target;
                var canvasRect = (RectTransform)canvas.transform;
                canvasRect.sizeDelta = new Vector2(1080, 2400);
                canvasRect.localScale = Vector3.one;
                layout.ApplyLayout();
                Canvas.ForceUpdateCanvases();
                var fields = new SerializedObject(layout);
                var names = new[] { "_nameInput", "_ageInput", "_confirmButton" };
                var controls = Array.ConvertAll(names, name => (RectTransform)fields.FindProperty(name).objectReferenceValue);
                var positions = Array.ConvertAll(controls, rect => rect.anchoredPosition);
                var sizes = Array.ConvertAll(controls, rect => rect.sizeDelta);
                // Android GameActivity reported this top-origin rectangle on a 1080 x 2400 phone.
                layout.ApplyKeyboardLayout(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2294), new Rect(0, 1517, 1080, 883), true, true, true);
                for (int i = 0; i < controls.Length; i++)
                {
                    var control = controls[i];
                    var corners = new Vector3[4];
                    control.GetWorldCorners(corners);
                    float bottom = (canvasRect.InverseTransformPoint(corners[0]).y - canvasRect.rect.yMin) / canvasRect.rect.height * 2400;
                    float top = (canvasRect.InverseTransformPoint(corners[1]).y - canvasRect.rect.yMin) / canvasRect.rect.height * 2400;
                    Assert.That(bottom, Is.GreaterThanOrEqualTo(883), names[i] + " must remain above the observed keyboard.");
                    Assert.That(top, Is.LessThanOrEqualTo(2294), names[i] + " must remain below the top safe inset.");
                }
                layout.ApplyKeyboardLayout(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2294), Rect.zero, false, false, true);
                for (int i = 0; i < controls.Length; i++)
                {
                    Assert.That(controls[i].anchoredPosition, Is.EqualTo(positions[i]), names[i]);
                    Assert.That(controls[i].sizeDelta, Is.EqualTo(sizes[i]), names[i]);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(target);
            }
        }

        [Test] public void KeyboardCloseRestoresEveryAuthoredControlExactly()
        {
            Build(1080,2400);var display=new Vector2(1080,2400);var safe=new Rect(Vector2.zero,display);
            var controls=Controls();var positions=Array.ConvertAll(controls,rect=>rect.anchoredPosition);var sizes=Array.ConvertAll(controls,rect=>rect.sizeDelta);
            int originalFont=_name.GetComponent<InputField>().textComponent.fontSize;
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,1080,1000),true,true,false);
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,false,false);
            for(int i=0;i<controls.Length;i++){Assert.That(controls[i].anchoredPosition,Is.EqualTo(positions[i]),controls[i].name);Assert.That(controls[i].sizeDelta,Is.EqualTo(sizes[i]),controls[i].name);}
            Assert.That(_name.GetComponent<InputField>().textComponent.fontSize,Is.EqualTo(originalFont));
        }

        [Test] public void BlurKeepsTheRaisedFormUntilTheVisibleKeyboardCloses()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(Vector2.zero,display);
            Vector2 original=_confirm.anchoredPosition;var keyboard=new Rect(0,0,720,560);
            _layout.ApplyKeyboardLayout(display,safe,keyboard,true,true,false);
            Vector2 raised=_confirm.anchoredPosition;
            Assert.That(raised,Is.Not.EqualTo(original));
            _layout.ApplyKeyboardLayout(display,safe,keyboard,true,false,false);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(raised),"Continue must not jump when it takes focus from an input.");
            AssertForm(display,safe,560);
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,false,false);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original));
        }

        [Test] public void KeyboardClosingDuringAPressKeepsContinueFixedThroughRelease()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(Vector2.zero,display);
            Vector2 original=_confirm.anchoredPosition;
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,720,560),true,true,false);
            Vector2 raised=_confirm.anchoredPosition;
            // Native deselection may close the IME on pointer-down, before the click arrives on pointer-up.
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,false,false,true);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(raised));
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,false,false,true);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(raised),"The release frame is still part of the same interaction.");
            _layout.ApplyKeyboardLayout(display,safe,Rect.zero,false,false,false,false);
            Assert.That(_confirm.anchoredPosition,Is.EqualTo(original));
        }

        [Test] public void EditingHidesOnlyAuthoredDecorationAndRestoresItsPreviousVisibility()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(Vector2.zero,display);
            var visible=Node("Portrait decoration",_safe).gameObject;
            var hidden=Node("Unused ornament",_safe).gameObject;hidden.SetActive(false);
            var fields=new SerializedObject(_layout);var targets=fields.FindProperty("_keyboardHidden");
            targets.arraySize=2;targets.GetArrayElementAtIndex(0).objectReferenceValue=visible;
            targets.GetArrayElementAtIndex(1).objectReferenceValue=hidden;fields.ApplyModifiedPropertiesWithoutUndo();
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,720,560),true,true,false);
            Assert.That(visible.activeSelf,Is.False);Assert.That(hidden.activeSelf,Is.False);
            Assert.That(_name.gameObject.activeInHierarchy,Is.True);Assert.That(_confirm.gameObject.activeInHierarchy,Is.True);
            _layout.enabled=false;
            Assert.That(visible.activeSelf,Is.True);Assert.That(hidden.activeSelf,Is.False);
        }

        [Test] public void RepeatedRenderAndResizeDoNotAccumulateOffsetsAndDisableRestoresTheNewBaseline()
        {
            Build(720,1280);var display=new Vector2(720,1280);var safe=new Rect(Vector2.zero,display);var keyboard=new Rect(0,0,720,560);
            _layout.ApplyKeyboardLayout(display,safe,keyboard,true,true,false);Vector2 shifted=_name.anchoredPosition;
            _layout.ApplyKeyboardLayout(display,safe,keyboard,true,true,false);Assert.That(_name.anchoredPosition,Is.EqualTo(shifted));
            Object.DestroyImmediate(_target);_target=new RenderTexture(1080,2400,0);_camera.targetTexture=_target;((RectTransform)_canvas.transform).sizeDelta=new Vector2(1080,2400);
            _layout.ApplyLayout();Vector2 resized=_name.anchoredPosition;Vector2 resizedSize=_name.sizeDelta;
            display=new Vector2(1080,2400);safe=new Rect(Vector2.zero,display);
            _layout.ApplyKeyboardLayout(display,safe,new Rect(0,0,1080,1000),true,true,false);AssertForm(display,safe,1000);
            _layout.enabled=false;Assert.That(_name.anchoredPosition,Is.EqualTo(resized));Assert.That(_name.sizeDelta,Is.EqualTo(resizedSize));
        }

        private RectTransform[] Controls()=>new[]{_name,_age,_confirm,_nameLabel,_ageLabel,_error};
        private void AssertForm(Vector2 display,Rect safe,float keyboardTop)
        {
            foreach(var control in Controls())
            {
                Rect bounds=ScreenBounds(control,display);
                Assert.That(bounds.yMin,Is.GreaterThanOrEqualTo(keyboardTop-1),control.name+" must clear the keyboard.");
                Assert.That(bounds.yMax,Is.LessThanOrEqualTo(safe.yMax+1),control.name+" must clear the top inset.");
                Assert.That(bounds.xMin,Is.GreaterThanOrEqualTo(safe.xMin-1),control.name);Assert.That(bounds.xMax,Is.LessThanOrEqualTo(safe.xMax+1),control.name);
            }
            foreach(var control in new[]{_name,_age,_confirm})Assert.That(ScreenBounds(control,display).height,Is.GreaterThanOrEqualTo(44),control.name+" cannot shrink below a usable target.");
            Assert.That(ScreenBounds(_name,display).Overlaps(ScreenBounds(_age,display)),Is.False);
            Assert.That(ScreenBounds(_name,display).Overlaps(ScreenBounds(_confirm,display)),Is.False);
            Assert.That(ScreenBounds(_age,display).Overlaps(ScreenBounds(_confirm,display)),Is.False);
            Assert.That(ScreenBounds(_nameLabel,display).Overlaps(ScreenBounds(_name,display)),Is.False);
        }
        private Rect ScreenBounds(RectTransform target,Vector2 display)
        {
            var rect=(RectTransform)_canvas.transform;Bounds bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(rect,target);
            return new Rect((bounds.min.x-rect.rect.xMin)/rect.rect.width*display.x,(bounds.min.y-rect.rect.yMin)/rect.rect.height*display.y,bounds.size.x/rect.rect.width*display.x,bounds.size.y/rect.rect.height*display.y);
        }
        private void Build(int width,int height)
        {
            _owner=new GameObject("Keyboard layout fixture",typeof(RectTransform));_owner.SetActive(false);_canvas=_owner.AddComponent<Canvas>();_canvas.renderMode=RenderMode.WorldSpace;((RectTransform)_canvas.transform).sizeDelta=new Vector2(width,height);
            var cameraObject=new GameObject("Layout camera",typeof(Camera));cameraObject.transform.SetParent(_owner.transform,false);_camera=cameraObject.GetComponent<Camera>();_camera.enabled=false;_target=new RenderTexture(width,height,0);_camera.targetTexture=_target;_canvas.worldCamera=_camera;
            _safe=Node("Safe",_owner.transform);var panel=Node("Identity",_safe);_name=Input("Name",false);_age=Input("Age",true);_nameLabel=Node("Name label",_safe);_ageLabel=Node("Age label",_safe);_confirm=Node("Continue",_safe);_confirm.gameObject.AddComponent<Button>();_error=Node("Error",_safe);
            var gilded=_owner.AddComponent<GildedLayout>();Assign(gilded,"_root",_safe);Assign(gilded,"_canvas",_canvas);
            var fields=new SerializedObject(gilded);var targets=fields.FindProperty("_targets");var placements=fields.FindProperty("_placements");
            var nodes=new[]{panel,_nameLabel,_ageLabel,_name,_age,_confirm,_error};var rectangles=new[]{new Rect(52,1268,837,140),new Rect(94,1282,500,35),new Rect(664,1282,160,35),new Rect(71,1318,557,76),new Rect(654,1318,216,76),new Rect(52,1444,837,105),new Rect(60,1410,821,32)};
            targets.arraySize=placements.arraySize=nodes.Length;for(int i=0;i<nodes.Length;i++){targets.GetArrayElementAtIndex(i).objectReferenceValue=nodes[i];placements.GetArrayElementAtIndex(i).rectValue=rectangles[i];}fields.ApplyModifiedPropertiesWithoutUndo();
            _layout=_owner.AddComponent<ChoiceSelectionLayout>();Assign(_layout,"_gildedLayout",gilded);Assign(_layout,"_safeArea",_safe);Assign(_layout,"_identityPanel",panel);Assign(_layout,"_nameInput",_name);Assign(_layout,"_ageInput",_age);Assign(_layout,"_nameLabel",_nameLabel);Assign(_layout,"_ageLabel",_ageLabel);Assign(_layout,"_confirmButton",_confirm);Assign(_layout,"_errorLabel",_error);
            fields=new SerializedObject(_layout);fields.FindProperty("_isCharacterSelection").boolValue=true;fields.ApplyModifiedPropertiesWithoutUndo();_owner.SetActive(true);_layout.ApplyLayout();Canvas.ForceUpdateCanvases();
        }
        private RectTransform Input(string name,bool age)
        {
            var rect=Node(name,_safe);var input=rect.gameObject.AddComponent<InputField>();input.contentType=age?InputField.ContentType.IntegerNumber:InputField.ContentType.Standard;input.keyboardType=age?TouchScreenKeyboardType.NumberPad:TouchScreenKeyboardType.Default;input.characterLimit=age?3:24;
            var text=Node("Text",rect).gameObject.AddComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=32;PortraitResponsiveLayout.Stretch(text.rectTransform);input.textComponent=text;return rect;
        }
        private static RectTransform Node(string name,Transform parent)
        {var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=Vector2.zero;rect.sizeDelta=Vector2.one;return rect;}
        private static void Assign(Object target,string field,Object value)
        {var fields=new SerializedObject(target);fields.FindProperty(field).objectReferenceValue=value;fields.ApplyModifiedPropertiesWithoutUndo();}
    }
}
