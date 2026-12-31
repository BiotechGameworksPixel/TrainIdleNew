using System;
using System.Globalization;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>Number style for big values: 1.23M, 1.23e6, or engineering 1.23e6 (exponent a multiple of 3).</summary>
    public enum NumberNotation { Suffixes, Scientific, Engineering }

    /// <summary>
    /// Large number for currencies and resources: mantissa in [1,10) (sign carried by the mantissa)
    /// times 10^exponent. Precision is 14 significant digits, which is plenty for an idle game.
    /// Serializable with <see cref="JsonUtility"/> and the Unity inspector.
    /// </summary>
    [Serializable]
    public struct BigNumber : IComparable<BigNumber>, IEquatable<BigNumber>
    {
        // Adding numbers whose exponents differ by more than this changes nothing (double precision).
        private const int PrecisionDigits = 15;
        private const int MantissaDecimals = 13;

        private static readonly string[] Suffixes =
            { "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc" };

        [SerializeField] private double mantissa;
        [SerializeField] private int exponent;

        public static readonly BigNumber Zero = default;
        public static readonly BigNumber One = new BigNumber(1d);

        public BigNumber(double value)
        {
            this = Normalize(value, 0);
        }

        public bool IsZero => mantissa == 0d;
        public bool IsNegative => mantissa < 0d;
        public int Exponent => exponent;

        private static BigNumber Normalize(double m, int e)
        {
            if (m == 0d || double.IsNaN(m)) return default;
            if (double.IsInfinity(m)) throw new OverflowException("BigNumber cannot be created from infinity.");

            int shift = (int)Math.Floor(Math.Log10(Math.Abs(m)));
            if (shift != 0)
            {
                m /= Math.Pow(10d, shift);
                e += shift;
            }

            // Guard against floating point error in log10 / pow.
            double abs = Math.Abs(m);
            if (abs >= 10d) { m /= 10d; e++; }
            else if (abs < 1d) { m *= 10d; e--; }

            // Round away floating point noise (100 - 40 must equal 60 exactly) so that equality and
            // affordability checks behave. 14 significant digits is far beyond what the UI shows.
            m = Math.Round(m, MantissaDecimals);
            if (Math.Abs(m) >= 10d) { m /= 10d; e++; }

            BigNumber result = default;
            result.mantissa = m;
            result.exponent = e;
            return result;
        }

        public double ToDouble()
        {
            if (mantissa == 0d) return 0d;
            if (exponent > 308) return mantissa > 0 ? double.PositiveInfinity : double.NegativeInfinity;
            if (exponent < -323) return 0d;
            return mantissa * Math.Pow(10d, exponent);
        }

        public static BigNumber Abs(BigNumber value) => value.mantissa < 0d ? -value : value;
        public static BigNumber Max(BigNumber a, BigNumber b) => a >= b ? a : b;
        public static BigNumber Min(BigNumber a, BigNumber b) => a <= b ? a : b;

        /// <summary>Rounds down to a whole number (exact only below ~1e15, beyond that the value is already whole).</summary>
        public BigNumber Floor()
        {
            if (exponent >= PrecisionDigits) return this;
            return new BigNumber(Math.Floor(ToDouble()));
        }

        /// <summary>
        /// value^power, computed through log10 so it works for huge results.
        /// Result is accurate to ~1e-12 relative, not bit-exact. Value must be positive.
        /// </summary>
        public static BigNumber Pow(BigNumber value, double power)
        {
            if (value.mantissa == 0d) return power == 0d ? One : Zero;
            if (value.mantissa < 0d) throw new ArgumentException("Pow requires a positive base.", nameof(value));
            if (power == 0d) return One;

            double log10 = (Math.Log10(value.mantissa) + value.exponent) * power;
            double floor = Math.Floor(log10);
            return Normalize(Math.Pow(10d, log10 - floor), (int)floor);
        }

        // ---- Operators ----

        public static BigNumber operator -(BigNumber a)
        {
            if (a.mantissa == 0d) return a;
            a.mantissa = -a.mantissa;
            return a;
        }

        public static BigNumber operator +(BigNumber a, BigNumber b)
        {
            if (a.mantissa == 0d) return b;
            if (b.mantissa == 0d) return a;

            if (a.exponent < b.exponent) { BigNumber t = a; a = b; b = t; }

            int diff = a.exponent - b.exponent;
            if (diff > PrecisionDigits) return a;

            return Normalize(a.mantissa + b.mantissa * Math.Pow(10d, -diff), a.exponent);
        }

        public static BigNumber operator -(BigNumber a, BigNumber b) => a + (-b);

        public static BigNumber operator *(BigNumber a, BigNumber b)
        {
            if (a.mantissa == 0d || b.mantissa == 0d) return default;
            return Normalize(a.mantissa * b.mantissa, a.exponent + b.exponent);
        }

        public static BigNumber operator /(BigNumber a, BigNumber b)
        {
            if (b.mantissa == 0d) throw new DivideByZeroException();
            if (a.mantissa == 0d) return default;
            return Normalize(a.mantissa / b.mantissa, a.exponent - b.exponent);
        }

        public static implicit operator BigNumber(double value) => new BigNumber(value);
        public static implicit operator BigNumber(int value) => new BigNumber(value);
        public static implicit operator BigNumber(long value) => new BigNumber(value);
        public static explicit operator double(BigNumber value) => value.ToDouble();

        public static bool operator ==(BigNumber a, BigNumber b) => a.Equals(b);
        public static bool operator !=(BigNumber a, BigNumber b) => !a.Equals(b);
        public static bool operator <(BigNumber a, BigNumber b) => a.CompareTo(b) < 0;
        public static bool operator >(BigNumber a, BigNumber b) => a.CompareTo(b) > 0;
        public static bool operator <=(BigNumber a, BigNumber b) => a.CompareTo(b) <= 0;
        public static bool operator >=(BigNumber a, BigNumber b) => a.CompareTo(b) >= 0;

        // ---- Comparison ----

        public int CompareTo(BigNumber other)
        {
            int signA = Math.Sign(mantissa);
            int signB = Math.Sign(other.mantissa);
            if (signA != signB) return signA.CompareTo(signB);
            if (signA == 0) return 0;

            int magnitude = exponent != other.exponent
                ? exponent.CompareTo(other.exponent)
                : Math.Abs(mantissa).CompareTo(Math.Abs(other.mantissa));
            return magnitude * signA;
        }

        public bool Equals(BigNumber other) => mantissa == other.mantissa && exponent == other.exponent;
        public override bool Equals(object obj) => obj is BigNumber other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(mantissa, exponent);

        // ---- Formatting ----

        public override string ToString() => ToString(2);

        /// <summary>How big numbers are written everywhere in the UI (Settings ▸ Game ▸ Number format).</summary>
        public static NumberNotation Notation = NumberNotation.Suffixes;

        /// <summary>Formats as "1.23K", "4.5M", ... falling back to "1.23e45" past the suffix table.
        /// <see cref="Notation"/> switches to scientific ("1.23e6") or engineering ("1.23e6", exponents in steps of 3).</summary>
        public string ToString(int decimals)
        {
            if (mantissa == 0d) return "0";

            string format = decimals > 0 ? "0." + new string('#', decimals) : "0";
            CultureInfo culture = CultureInfo.InvariantCulture;

            // Cents only count while there are a few: "$4.25", but "$297".
            if (exponent < 3) return ToDouble().ToString(exponent >= 1 ? "0" : format, culture);

            if (Notation == NumberNotation.Scientific)
                return mantissa.ToString(format, culture) + "e" + exponent.ToString(culture);
            if (Notation == NumberNotation.Engineering)
            {
                int e3 = exponent - exponent % 3;
                return (mantissa * Math.Pow(10d, exponent - e3)).ToString(format, culture) + "e" + e3.ToString(culture);
            }

            int group = exponent / 3;
            if (group < Suffixes.Length)
            {
                double scaled = mantissa * Math.Pow(10d, exponent - group * 3);
                return scaled.ToString(format, culture) + Suffixes[group];
            }

            return mantissa.ToString("0.00", culture) + "e" + exponent.ToString(culture);
        }
    }
}
