using System;
using UnityEngine;

namespace UnityCoder.Outline
{
    public enum OutlinePlacement { Outer, Inner, Both, FillOnly }
    public enum OutlineVisibility { VisibleOnly, Always, XRay }
    public enum OutlinePattern { Solid, Dashed, MarchingAnts, Pulse }
    public enum OutlineKernel { Rounded, Box }
    public enum OutlineQuality { Auto, Quest, Balanced, High, Ultra }

    [Serializable]
    public struct OutlineStyle : IEquatable<OutlineStyle>
    {
        [ColorUsage(true, true)] public Color color;
        [ColorUsage(true, true)] public Color occludedColor;
        [ColorUsage(true, true)] public Color alternateColor;
        [Range(0.5f, 16f)] public float width;
        public OutlinePlacement placement;
        public OutlineVisibility visibility;
        public OutlinePattern pattern;
        public OutlineKernel kernel;
        [Tooltip("Combine renderers with identical settings into one silhouette. Disable to draw separate renderer boundaries (more passes).")]
        public bool mergeSameStyle;
        [Range(0f, 1f)] public float fillOpacity;
        [Range(0f, 1f)] public float occludedOpacity;
        [Range(2f, 64f)] public float patternLength;
        [Range(-120f, 120f)] public float patternSpeed;
        [Range(0f, 1f)] public float pulseMinimum;
        [Range(0f, 10f)] public float pulseFrequency;

        public static OutlineStyle Default => new OutlineStyle
        {
            color = new Color(0.1f, 1f, 0.8f, 1f),
            occludedColor = new Color(0.2f, 0.65f, 1f, 1f),
            alternateColor = Color.black,
            width = 3f,
            placement = OutlinePlacement.Outer,
            visibility = OutlineVisibility.VisibleOnly,
            pattern = OutlinePattern.Solid,
            kernel = OutlineKernel.Rounded,
            mergeSameStyle = true,
            fillOpacity = 0f,
            occludedOpacity = 0.45f,
            patternLength = 12f,
            patternSpeed = 24f,
            pulseMinimum = 0.25f,
            pulseFrequency = 1.5f
        };

        public static OutlineStyle MarchingAnts
        {
            get
            {
                var s = Default;
                s.color = Color.white;
                s.alternateColor = Color.black;
                s.pattern = OutlinePattern.MarchingAnts;
                s.width = 2f;
                return s;
            }
        }

        public OutlineStyle WithColor(Color value)
        {
            var s = this;
            s.color = value;
            return s;
        }

        internal OutlineStyle Sanitized()
        {
            var s = this;
            s.width = Mathf.Clamp(width, 0.5f, 16f);
            s.fillOpacity = Mathf.Clamp01(fillOpacity);
            s.occludedOpacity = Mathf.Clamp01(occludedOpacity);
            s.patternLength = Mathf.Clamp(patternLength, 2f, 64f);
            s.patternSpeed = Mathf.Clamp(patternSpeed, -120f, 120f);
            s.pulseMinimum = Mathf.Clamp01(pulseMinimum);
            s.pulseFrequency = Mathf.Clamp(pulseFrequency, 0f, 10f);
            return s;
        }

        public bool Equals(OutlineStyle s) => color.Equals(s.color) && occludedColor.Equals(s.occludedColor)
            && alternateColor.Equals(s.alternateColor) && width.Equals(s.width) && placement == s.placement
            && visibility == s.visibility && pattern == s.pattern && kernel == s.kernel && mergeSameStyle == s.mergeSameStyle
            && fillOpacity.Equals(s.fillOpacity) && occludedOpacity.Equals(s.occludedOpacity)
            && patternLength.Equals(s.patternLength) && patternSpeed.Equals(s.patternSpeed)
            && pulseMinimum.Equals(s.pulseMinimum) && pulseFrequency.Equals(s.pulseFrequency);
        public override bool Equals(object obj) => obj is OutlineStyle s && Equals(s);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = color.GetHashCode();
                h = h * 31 + occludedColor.GetHashCode(); h = h * 31 + alternateColor.GetHashCode();
                h = h * 31 + width.GetHashCode(); h = h * 31 + (int)placement;
                h = h * 31 + (int)visibility; h = h * 31 + (int)pattern; h = h * 31 + (int)kernel;
                h = h * 31 + mergeSameStyle.GetHashCode();
                h = h * 31 + fillOpacity.GetHashCode(); h = h * 31 + occludedOpacity.GetHashCode();
                h = h * 31 + patternLength.GetHashCode(); h = h * 31 + patternSpeed.GetHashCode();
                h = h * 31 + pulseMinimum.GetHashCode(); h = h * 31 + pulseFrequency.GetHashCode();
                return h;
            }
        }
    }

    internal readonly struct QualityConfig
    {
        public readonly float scale;
        public readonly int directions, rings;
        QualityConfig(float scale, int directions, int rings)
        { this.scale = scale; this.directions = directions; this.rings = rings; }
        public static QualityConfig Get(OutlineQuality quality)
        {
            if (quality == OutlineQuality.Auto)
                quality = Application.platform == RuntimePlatform.Android ? OutlineQuality.Quest : OutlineQuality.High;
            switch (quality)
            {
                case OutlineQuality.Quest: return new QualityConfig(0.5f, 8, 2);
                case OutlineQuality.Balanced: return new QualityConfig(0.75f, 8, 4);
                case OutlineQuality.Ultra: return new QualityConfig(1f, 16, 8);
                default: return new QualityConfig(1f, 8, 6);
            }
        }
    }
}
