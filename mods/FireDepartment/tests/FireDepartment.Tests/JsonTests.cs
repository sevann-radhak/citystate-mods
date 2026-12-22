using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class JsonTests
    {
        public static IEnumerable<object[]> BrokenTexts()
        {
            string[] texts =
            {
                "",
                "   ",
                "{",
                "}",
                "[1,]",
                "{\"a\" 1}",
                "{\"a\":1,}",
                "01",
                "1.",
                "1e",
                "-",
                "tru",
                "nul",
                "\"abc",
                "\"\\x\"",
                "\"\\u12\"",
                "\"\\uZZZZ\"",
                "[1] 2",
                "{'a':1}",
                "NaN",
                "+1",
                "[1 2]",
                "\"a\u0001b\"",
            };
            foreach (string t in texts) yield return new object[] { t };
        }

        [Fact]
        public void Parses_all_value_types()
        {
            object value = Json.Parse(" {\"a\": [1, 2.5, \"x\", true, false, null], \"b\": {\"c\": -3e2}} ");
            var root = Assert.IsType<Dictionary<string, object>>(value);
            var list = Assert.IsType<List<object>>(root["a"]);
            Assert.Equal(1.0, list[0]);
            Assert.Equal(2.5, list[1]);
            Assert.Equal("x", list[2]);
            Assert.Equal(true, list[3]);
            Assert.Equal(false, list[4]);
            Assert.Null(list[5]);
            var inner = Assert.IsType<Dictionary<string, object>>(root["b"]);
            Assert.Equal(-300.0, inner["c"]);
        }

        [Fact]
        public void Parses_escapes_and_unicode()
        {
            Assert.Equal("a\"b\\c/d\n\t\b\f\r", Json.Parse("\"a\\\"b\\\\c\\/d\\n\\t\\b\\f\\r\""));
            Assert.Equal("A\u00e9", Json.Parse("\"\\u0041\\u00E9\""));
        }

        [Theory]
        [MemberData(nameof(BrokenTexts))]
        public void Broken_text_throws_format_exception(string text)
        {
            Assert.Throws<FormatException>(() => Json.Parse(text));
        }

        [Fact]
        public void Null_text_throws_format_exception()
        {
            Assert.Throws<FormatException>(() => Json.Parse(null));
        }

        [Fact]
        public void Depth_of_64_is_allowed_and_65_throws()
        {
            string ok = new string('[', 64) + new string(']', 64);
            Json.Parse(ok);

            string tooDeep = new string('[', 65) + new string(']', 65);
            Assert.Throws<FormatException>(() => Json.Parse(tooDeep));
        }

        [Fact]
        public void Depth_of_objects_has_the_same_limit()
        {
            Json.Parse(NestedObjects(64));
            Assert.Throws<FormatException>(() => Json.Parse(NestedObjects(65)));
        }

        private static string NestedObjects(int levels)
        {
            var text = new StringBuilder();
            for (int i = 0; i < levels - 1; i++) text.Append("{\"a\":");
            text.Append("{}").Append('}', levels - 1);
            return text.ToString();
        }

        [Fact]
        public void Text_after_the_value_throws()
        {
            Assert.Throws<FormatException>(() => Json.Parse("{} x"));
        }

        [Fact]
        public void Write_escapes_and_round_trips_strings()
        {
            string text = "quote \" backslash \\ newline \n control \u0001 unicode \u00e9";
            string written = Json.Write(text);
            Assert.Equal(text, Json.Parse(written));
            Assert.Contains("\\u0001", written);
        }

        [Fact]
        public void Write_numbers_round_trip_and_nan_is_null()
        {
            Assert.Equal("7", Json.Write(7));
            Assert.Equal("123456789012", Json.Write(123456789012L));
            Assert.Equal("1.5", Json.Write(1.5f));
            Assert.Equal("0.1", Json.Write(0.1));
            Assert.Equal("null", Json.Write(double.NaN));
            Assert.Equal("null", Json.Write(double.PositiveInfinity));
            Assert.Equal("null", Json.Write(float.NegativeInfinity));

            double value = 0.1 + 0.2;
            Assert.Equal(value, (double)Json.Parse(Json.Write(value)));
        }

        [Fact]
        public void Write_then_parse_of_a_nested_structure_gives_the_same_structure()
        {
            var inner = new List<object> { 1, "two", true, null };
            var root = new Dictionary<string, object> { { "n", inner }, { "flag", false } };
            string text = Json.Write(root);
            Assert.Equal("{\"n\":[1,\"two\",true,null],\"flag\":false}", text);
            var back = Assert.IsType<Dictionary<string, object>>(Json.Parse(text));
            Assert.Equal(false, back["flag"]);
            Assert.Equal(1.0, Assert.IsType<List<object>>(back["n"])[0]);
        }

        [Fact]
        public void Write_rejects_unsupported_types()
        {
            Assert.Throws<ArgumentException>(() => Json.Write(new StringBuilder()));
        }

        [Fact]
        public void Numbers_do_not_depend_on_the_culture()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                foreach (string name in new[] { "es-CO", "de-DE" })
                {
                    CultureInfo.CurrentCulture = new CultureInfo(name);
                    Assert.Equal("1.5", Json.Write(1.5));
                    Assert.Equal(1.5, Json.Parse("1.5"));
                    Assert.Equal(-0.25, Json.Parse("-0.25"));
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }
    }
}
