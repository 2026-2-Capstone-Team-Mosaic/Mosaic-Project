using Mosaic.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    internal static class ConveyorThumbnail
    {
        public static RenderTexture Render(FacilityDefinition definition)
        {
            // Keep the temporary model in a separate part of the scene and out of the game camera.
            var stage = new GameObject("Conveyor thumbnail stage");
            stage.transform.position = Vector3.right * 4096f;
            try
            {
                var model = definition.CreateConveyorVisual(stage.transform, 1f);
                model.Apply(ConveyorConnections.Up | ConveyorConnections.Down, Direction.Up);
                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return null;

                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                var cameraObject = new GameObject("Thumbnail camera");
                cameraObject.transform.SetParent(stage.transform, false);
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.orthographic = true;
                camera.aspect = 1f;

                var rotation = Quaternion.Euler(32f, -32f, 0f);
                float horizontal = ProjectedExtent(bounds.extents, rotation * Vector3.right);
                float vertical = ProjectedExtent(bounds.extents, rotation * Vector3.up);
                camera.orthographicSize = Mathf.Max(0.01f, Mathf.Max(horizontal, vertical) * 1.05f);
                float distance = bounds.extents.magnitude + 1f;
                camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * distance, rotation);
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 2f * distance;

                var texture = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Conveyor toolbar thumbnail"
                };
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    return texture;
                }

                Object.Destroy(texture);
                Debug.LogWarning("The current render pipeline cannot render the conveyor toolbar thumbnail.");
                return null;
            }
            finally
            {
                stage.SetActive(false);
                Object.Destroy(stage);
            }
        }

        public static void Attach(Transform button, RenderTexture thumbnail)
        {
            if (thumbnail == null) return;

            var preview = new GameObject("Model preview", typeof(RectTransform), typeof(RawImage));
            var image = preview.GetComponent<RawImage>();
            image.texture = thumbnail;
            image.raycastTarget = false;

            var rect = image.rectTransform;
            rect.SetParent(button, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(6f, 6f);
            rect.offsetMax = new Vector2(-6f, -6f);
        }

        private static float ProjectedExtent(Vector3 extent, Vector3 axis) =>
            extent.x * Mathf.Abs(axis.x) + extent.y * Mathf.Abs(axis.y) + extent.z * Mathf.Abs(axis.z);
    }
}
