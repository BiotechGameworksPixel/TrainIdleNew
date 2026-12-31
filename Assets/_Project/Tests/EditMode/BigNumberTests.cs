using NUnit.Framework;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Tests
{
    public class BigNumberTests
    {
        private static void AssertClose(BigNumber expected, BigNumber actual)
        {
            double e = expected.ToDouble(), a = actual.ToDouble();
            Assert.AreEqual(e, a, System.Math.Abs(e) * 1e-9, $"expected {expected} but was {actual}");
        }

        [Test]
        public void Zero_IsNormalized()
        {
            Assert.IsTrue(BigNumber.Zero.IsZero);
            Assert.AreEqual(BigNumber.Zero, new BigNumber(0d));
            Assert.AreEqual(BigNumber.Zero, BigNumber.One - BigNumber.One);
        }

        [Test]
        public void RoundTripsDouble()
        {
            Assert.AreEqual(12345.678, new BigNumber(12345.678).ToDouble(), 1e-9);
            Assert.AreEqual(0.00042, new BigNumber(0.00042).ToDouble(), 1e-15);
            Assert.AreEqual(-77d, new BigNumber(-77d).ToDouble(), 1e-12);
        }

        [Test]
        public void AddAndSubtract()
        {
            AssertClose(new BigNumber(150), new BigNumber(100) + new BigNumber(50));
            AssertClose(new BigNumber(50), new BigNumber(100) - new BigNumber(50));
            AssertClose(new BigNumber(-50), new BigNumber(50) - new BigNumber(100));
        }

        [Test]
        public void Add_VeryDifferentMagnitudes_KeepsLarger()
        {
            BigNumber huge = BigNumber.Pow(new BigNumber(10), 100);
            Assert.AreEqual(huge, huge + BigNumber.One);
        }

        [Test]
        public void MultiplyAndDivide()
        {
            AssertClose(new BigNumber(6000), new BigNumber(20) * new BigNumber(300));
            AssertClose(new BigNumber(4), new BigNumber(100) / new BigNumber(25));
            Assert.Throws<System.DivideByZeroException>(() => { var _ = BigNumber.One / BigNumber.Zero; });
        }

        [Test]
        public void Pow_IsAccurate()
        {
            AssertClose(new BigNumber(1024), BigNumber.Pow(new BigNumber(2), 10));
            AssertClose(BigNumber.One, BigNumber.Pow(new BigNumber(7.5), 0));
            Assert.AreEqual(300, BigNumber.Pow(new BigNumber(10), 300).Exponent);
        }

        [Test]
        public void Comparison()
        {
            Assert.IsTrue(new BigNumber(5) < new BigNumber(6));
            Assert.IsTrue(new BigNumber(1e20) > new BigNumber(9e19));
            Assert.IsTrue(new BigNumber(-5) < BigNumber.Zero);
            Assert.IsTrue(new BigNumber(-100) < new BigNumber(-5));
            Assert.IsTrue(BigNumber.Zero < new BigNumber(0.001));
            Assert.IsTrue(new BigNumber(3) >= new BigNumber(3));
        }

        [Test]
        public void ArithmeticNoise_DoesNotBreakEquality()
        {
            Assert.AreEqual(new BigNumber(0.3), new BigNumber(0.1) + new BigNumber(0.2));
            Assert.AreEqual(new BigNumber(60), new BigNumber(100) - new BigNumber(40));
            Assert.IsTrue(new BigNumber(0.1) * new BigNumber(3) >= new BigNumber(0.3));
        }

        [Test]
        public void Floor()
        {
            Assert.AreEqual(new BigNumber(12), new BigNumber(12.9).Floor());
        }

        [TestCase(0d, "0")]
        [TestCase(5d, "5")]
        [TestCase(4.25d, "4.25")]
        [TestCase(297.7d, "298")]
        [TestCase(999d, "999")]
        [TestCase(1500d, "1.5K")]
        [TestCase(2_500_000d, "2.5M")]
        [TestCase(1e9, "1B")]
        [TestCase(3.21e12, "3.21T")]
        public void Formatting(double value, string expected)
        {
            Assert.AreEqual(expected, new BigNumber(value).ToString());
        }

        [Test]
        public void Formatting_BeyondSuffixes_UsesScientific()
        {
            Assert.AreEqual("1.00e60", BigNumber.Pow(new BigNumber(10), 60).ToString());
        }

        [Test]
        public void JsonRoundTrip()
        {
            BigNumber original = BigNumber.Pow(new BigNumber(10), 42) * new BigNumber(3.5);
            string json = JsonUtility.ToJson(new Holder { value = original });
            Assert.AreEqual(original, JsonUtility.FromJson<Holder>(json).value);
        }

        [System.Serializable]
        private class Holder { public BigNumber value; }
    }
}
