using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;

namespace RiseOn.Platform.Platforms.Editor {
    internal sealed class StandInSurface : MonoBehaviour {
        private UIDocument content;
        private UIDocument display;
        private PanelSettings displaySettings;
        private RenderTexture texture;
        private Material material;
        private Surface surface;

        internal void Initialize(UIDocument document) {
            content = document;
            content.panelSettings.forceGammaRendering = true;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.riseon.platform/Runtime/Platforms/Editor/StandInSurface.shader");
            if (shader == null) throw new InvalidOperationException("Missing stand-in surface shader.");
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            var host = new GameObject("RiseOn Platform Surface");
            DontDestroyOnLoad(host);
            displaySettings = Instantiate(content.panelSettings);
            displaySettings.forceGammaRendering = false;
            displaySettings.sortingOrder = content.panelSettings.sortingOrder + 1;
            display = host.AddComponent<UIDocument>();
            display.panelSettings = displaySettings;
            display.rootVisualElement.pickingMode = PickingMode.Ignore;
            surface = new Surface(content.rootVisualElement, material);
            surface.style.position = Position.Absolute;
            surface.style.left = surface.style.right = surface.style.top = surface.style.bottom = 0;
            display.rootVisualElement.Add(surface);
            Resize();
        }

        private void Update() {
            Resize();
            surface.MarkDirtyRepaint();
        }

        private void Resize() {
            var width = Mathf.Max(1, Screen.width);
            var height = Mathf.Max(1, Screen.height);
            if (texture != null && texture.width == width && texture.height == height) return;
            if (texture != null) { texture.Release(); Destroy(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.DontSave };
            texture.Create();
            content.panelSettings.targetTexture = texture;
            content.panelSettings.clearColor = true;
            content.panelSettings.colorClearValue = Color.clear;
            material.mainTexture = texture;
        }

        private void OnDestroy() {
            if (display != null) Destroy(display.gameObject);
            if (displaySettings != null) Destroy(displaySettings);
            surface?.Dispose();
            if (material != null) Destroy(material);
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (content != null && content.panelSettings != null) Destroy(content.panelSettings);
        }

        private sealed class Surface : ImmediateModeElement, IDisposable {
            private readonly VisualElement source;
            private readonly Material material;
            private RenderTexture backdrop;
            private readonly CommandBuffer copyBackdrop = new() { name = "Stand-in backdrop" };
            internal Surface(VisualElement source, Material material) {
                this.source = source;
                this.material = material;
                focusable = true;
                RegisterCallback<PointerDownEvent>(e => { using var copy = PointerDownEvent.GetPooled(e); Forward(e, copy, e.position); });
                RegisterCallback<PointerMoveEvent>(e => { using var copy = PointerMoveEvent.GetPooled(e); Forward(e, copy, e.position); });
                RegisterCallback<PointerUpEvent>(e => { using var copy = PointerUpEvent.GetPooled(e); Forward(e, copy, e.position); });
                RegisterCallback<WheelEvent>(e => { using var copy = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, mousePosition = e.mousePosition, delta = e.delta, modifiers = e.modifiers }); Forward(e, copy, e.mousePosition); });
                RegisterCallback<KeyDownEvent>(e => { using var copy = KeyDownEvent.GetPooled(e.character, e.keyCode, e.modifiers); Forward(e, copy); });
                RegisterCallback<KeyUpEvent>(e => { using var copy = KeyUpEvent.GetPooled(e.character, e.keyCode, e.modifiers); Forward(e, copy); });
                RegisterCallback<NavigationSubmitEvent>(e => { using var copy = NavigationSubmitEvent.GetPooled(e.modifiers); Forward(e, copy); });
                RegisterCallback<NavigationCancelEvent>(e => { using var copy = NavigationCancelEvent.GetPooled(e.modifiers); Forward(e, copy); });
                RegisterCallback<NavigationMoveEvent>(e => { using var copy = NavigationMoveEvent.GetPooled(e.direction, e.modifiers); Forward(e, copy); });
            }

            public override bool ContainsPoint(Vector2 point) {
                var target = source.panel?.Pick(point);
                if (target == null) return false;
                while (target.parent != null && target.parent != source) target = target.parent;
                return target.parent == source && target.focusable;
            }

            private void Forward(EventBase original, EventBase copy, Vector2? point = null) {
                copy.target = point.HasValue ? source.panel.Pick(point.Value) : source.focusController.focusedElement as VisualElement ?? source;
                source.SendEvent(copy);
                original.StopImmediatePropagation();
            }

            public void Dispose() {
                copyBackdrop.Dispose();
                if (backdrop != null) { backdrop.Release(); Destroy(backdrop); }
            }

            protected override void ImmediateRepaint() {
                if (material.mainTexture == null) return;
                var active = RenderTexture.active;
                var width = active != null ? active.width : Screen.width;
                var height = active != null ? active.height : Screen.height;
                if (backdrop == null || backdrop.width != width || backdrop.height != height) {
                    if (backdrop != null) { backdrop.Release(); Destroy(backdrop); }
                    backdrop = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.DontSave };
                    backdrop.Create();
                    material.SetTexture("_Backdrop", backdrop);
                }
                copyBackdrop.Clear();
                copyBackdrop.Blit(BuiltinRenderTextureType.CurrentActive, backdrop);
                copyBackdrop.SetRenderTarget(active != null ? new RenderTargetIdentifier(active) : new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget));
                Graphics.ExecuteCommandBuffer(copyBackdrop);
                material.SetPass(0);
                GL.PushMatrix();
                GL.LoadOrtho();
                GL.Begin(GL.QUADS);
                GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0);
                GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0);
                GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0);
                GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0);
                GL.End();
                GL.PopMatrix();
            }
        }
    }
}