using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniatureStudio.Tests
{
    public class ProjectSetupTests
    {
        [Test]
        public void EnabledBuildScenesExist()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).ToArray();
            Assert.That(scenes, Is.Not.Empty);
            foreach (var scene in scenes)
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path), Is.Not.Null, scene.path);
            }
        }

        [Test]
        public void ActiveQualityUsesUniversalRenderPipeline()
        {
            var pipeline = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
            Assert.That(pipeline, Is.InstanceOf<UniversalRenderPipelineAsset>());
        }
    }
}
