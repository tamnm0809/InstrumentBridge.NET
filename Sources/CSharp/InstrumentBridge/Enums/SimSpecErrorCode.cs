namespace InstrumentBridge
{
    public enum SimSpecErrorCode : int
    {
        Success                 = 0,

        InitFailed              = -1,
        HandleInvalid           = -2,
        ParamsInvalid           = -3,
        FeatureNotSupported     = -4,
        OutOfRange              = -5,
        BufferTooSmall          = -6,
        NeedCloseSystem         = -7,

        IOTimeout               = -201,
        IOTransferedFailed      = -202,
        IOConnectionFailed      = -203,
        IOInvalidResponse       = -204,

        SpectrometerBusy        = -304,
        SpectrometerCanceled    = -305,
    }
}
