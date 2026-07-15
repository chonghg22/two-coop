using NUnit.Framework;
using UnityEngine;

namespace PaddleCoop.Tests
{
    public sealed class LayerContractTests : MetricTestBase
    {
        [Test]
        public void GroundLayerIsSix()
        {
            var actualLayer = LayerMask.NameToLayer("Ground");
            Metrics.Record("layer_ground", actualLayer, "index");

            Assert.That(actualLayer, Is.EqualTo(6));
        }

        [Test]
        public void VehicleLayerIsSeven()
        {
            var actualLayer = LayerMask.NameToLayer("Vehicle");
            Metrics.Record("layer_vehicle", actualLayer, "index");

            Assert.That(actualLayer, Is.EqualTo(7));
        }
    }
}
