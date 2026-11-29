using System;
using System.Collections.Generic;

namespace BusJam.Core.Data
{
    /// <summary>
    /// Type Object pattern: passenger "types" (colors) are data, not subclasses.
    /// Adding a new color = adding an entry to passenger_types.json, no code change.
    /// </summary>
    [Serializable]
    public sealed class PassengerType
    {
        public string code = "R";
        public string displayName = "Red";
        public string hexColor = "#E53935";

        public char Code => string.IsNullOrEmpty(code) ? '?' : code[0];
    }

    [Serializable]
    public sealed class PassengerTypeCatalog
    {
        public PassengerType[] types = Array.Empty<PassengerType>();

        [NonSerialized] private Dictionary<char, PassengerType> _lookup;

        public bool TryGet(char code, out PassengerType type)
        {
            BuildLookup();
            return _lookup.TryGetValue(code, out type);
        }

        public bool Contains(char code) => TryGet(code, out _);

        public IEnumerable<char> Codes
        {
            get
            {
                foreach (var t in types) yield return t.Code;
            }
        }

        private void BuildLookup()
        {
            if (_lookup != null) return;
            _lookup = new Dictionary<char, PassengerType>();
            foreach (var t in types)
            {
                if (t != null) _lookup[t.Code] = t;
            }
        }
    }
}
