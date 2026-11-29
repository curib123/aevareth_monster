using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class DivineCaptureFailureData
    {
        public string monsterId;
        public int failures;
    }

    public sealed partial class WorldProgress
    {
        // Even the lowest valid base odds reach the bonus cap before this bound.
        public const int MaximumDivineCaptureFailures = 400;
        private readonly Dictionary<string,int> _divineCaptureFailures =
            new Dictionary<string,int>(StringComparer.Ordinal);

        public int GetDivineCaptureFailures(string monsterId) => !string.IsNullOrEmpty(monsterId) &&
            _divineCaptureFailures.TryGetValue(monsterId,out int failures) ? failures : 0;

        internal void RecordDivineCaptureAttempt(string monsterId,bool captured)
        {
            if(!IsValidMonsterId(monsterId))throw new ArgumentException("A valid Divine family is required.",nameof(monsterId));
            if(captured)_divineCaptureFailures.Remove(monsterId);
            else _divineCaptureFailures[monsterId]=Math.Min(MaximumDivineCaptureFailures,GetDivineCaptureFailures(monsterId)+1);
        }

        internal IEnumerable<DivineCaptureFailureData> DivineCaptureFailures => _divineCaptureFailures
            .OrderBy(pair=>pair.Key,StringComparer.Ordinal)
            .Select(pair=>new DivineCaptureFailureData{monsterId=pair.Key,failures=pair.Value});

        internal void InitializeCaptureProtection(IEnumerable<DivineCaptureFailureData> records)
        {
            if(records==null)return;
            foreach(var record in records)_divineCaptureFailures.Add(record.monsterId,record.failures);
        }

        internal static bool ValidCaptureProtection(DivineCaptureFailureData[] records)
        {
            if(records==null)return true;
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var record in records)
                if(record==null||!IsValidMonsterId(record.monsterId)||!ids.Add(record.monsterId)||
                    record.failures<1||record.failures>MaximumDivineCaptureFailures)return false;
            return true;
        }
    }
}
