using System;
using System.Threading;

namespace Translation.Providers.DeepL
{
    /// <summary>
    /// Custom build: the earlier lines of the scene, for the DeepL API's
    /// "context" field. DeepL documents it as text that can influence a
    /// translation but is not translated itself, and does not bill it.
    ///
    /// Set around one translation by the caller and read only by the DeepL API
    /// engine, so no other engine's request changes: a stand-in engine (the
    /// free DeepL route when the API fails) still gets the plain line.
    /// </summary>
    public static class DeepLContext
    {
        private static readonly AsyncLocal<string> Value = new AsyncLocal<string>();

        public static string Current => Value.Value;

        public static IDisposable Use(string context)
        {
            var previous = Value.Value;
            Value.Value = string.IsNullOrWhiteSpace(context) ? null : context;
            return new Restore(previous);
        }

        private sealed class Restore : IDisposable
        {
            private readonly string _previous;
            private bool _done;

            public Restore(string previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                if (_done) return;
                _done = true;
                Value.Value = _previous;
            }
        }
    }
}
