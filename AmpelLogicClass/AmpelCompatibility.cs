using AlgorithmenLib.Compatibility;

namespace AmpelLib;

public static class AmpelCompatibility
{
    public static CompatibilityList<AmpelSignal> Create()
    {
        AmpelSignal[] signals = Enum.GetValues<AmpelSignal>();
        bool[,] matrix =
        {
            { false,true, false,true, false,false,false,false,true, false,false,true  },
            { true, false,false,false,true, true, false,false,true, false,false,false },
            { false,false,false,false,true, true, true, false,true, true, true, true  },
            { true, false,false,false,true, false,false,false,true, false,false,true  },
            { false,true, true, true, false,false,false,false,false,false,false,true  },
            { false,true, true, false,false,false,true, true, true, true, false,true  },
            { false,false,true, false,false,true, false,true, false,true, false,false },
            { false,false,false,false,false,true, true, false,false,false,true, true  },
            { true, true, true, true, false,true, false,false,false,false,true, true  },
            { false,false,true, false,false,true, true, false,false,false,true, false },
            { false,false,true, false,false,false,false,true, true, true, false,false },
            { true, false,true, true, true, true, false,true, true, false,false,false }
        };
        return CompatibilityListConverter.ToCompatibilityList(signals, matrix);
    }
}
