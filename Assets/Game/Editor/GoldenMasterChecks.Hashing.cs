using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class GoldenMasterChecks
{
    // ---- hashing ----------------------------------------------------------------------------------------------

    /// <summary>SHA-256 chain: digest = SHA256(previous digest || canonical bytes of the value).</summary>
    sealed class Chain
    {
        byte[] _digest = new byte[32];

        public void Add(object value)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(_digest);
                Write(writer, value);
                writer.Flush();
                using (var sha = SHA256.Create()) _digest = sha.ComputeHash(stream.ToArray());
            }
        }

        public string Hex() => BitConverter.ToString(_digest).Replace("-", "").ToLowerInvariant();

        static void Write(BinaryWriter w, object v)
        {
            switch (v)
            {
                case null: throw new NotSupportedException("null in golden state");
                case bool b: w.Write(b); return;
                case byte b: w.Write(b); return;
                case sbyte b: w.Write(b); return;
                case short n: w.Write(n); return;
                case ushort n: w.Write(n); return;
                case int n: w.Write(n); return;
                case uint n: w.Write(n); return;
                case long n: w.Write(n); return;
                case ulong n: w.Write(n); return;
                case float f: w.Write(BitConverter.SingleToInt32Bits(f)); return;
                case double d: w.Write(BitConverter.DoubleToInt64Bits(d)); return;
                case string s: w.Write(Encoding.UTF8.GetBytes(s)); return;
            }
            Type type = v.GetType();
            if (type.IsEnum)
            {
                Write(w, Convert.ChangeType(v, Enum.GetUnderlyingType(type)));
                return;
            }
            if (!type.IsValueType) throw new NotSupportedException("reference type in golden state: " + type.FullName);
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.Name, StringComparer
                .Ordinal))
            {
                w.Write(field.Name);
                Write(w, field.GetValue(v));
            }
        }
    }

    /// <summary>xorshift64*: a fixed algorithm, unlike System.Random whose sequence is an implementation detail.</summary>
    sealed class Rng
    {
        ulong _state;

        public Rng(ulong seed)
        {
            _state = seed * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;
        }

        ulong NextRaw()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        public int Next(int minInclusive, int maxExclusive) => minInclusive + (int)(NextRaw() % (ulong)(maxExclusive - minInclusive));
        public bool Chance(int percent) => Next(0, 100) < percent;
        public float Range(float min, float max) => min + (float)(NextRaw() >> 11) / (1UL << 53) * (max - min);
    }
}
