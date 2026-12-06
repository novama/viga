using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;

namespace Viga.Camera;

// Lists the DirectShow video inputs, as the Microsoft documentation describes it ("Selecting a Capture Device"): the
// system device enumerator gives a moniker for each device of the video input category, and each moniker's property
// bag holds FriendlyName and, for physical devices, DevicePath. OpenCV's DirectShow backend enumerates the same
// category, so its index N is the N-th device here; checked with a 720p and a 1080p camera, which opened at their
// maximum sizes by the index of their place in this list.
[SupportedOSPlatform("windows")]
internal static class DirectShowDevices
{
    private static readonly Guid SystemDeviceEnumClass = new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
    private static readonly Guid VideoInputDeviceCategory = new("860BB310-5D01-11D0-BD3B-00A0C911CE86");
    private static readonly Guid PropertyBagInterface = new("55272A00-42CB-11CE-8135-00AA004BB851");

    public static IReadOnlyList<CameraDevice> List()
    {
        var type = Type.GetTypeFromCLSID(SystemDeviceEnumClass, throwOnError: true)!;
        var enumerator = (ICreateDevEnum)Activator.CreateInstance(type)!;
        IEnumMoniker? monikers = null;
        try
        {
            var category = VideoInputDeviceCategory;
            // S_FALSE (1) and no enumerator: the category is empty.
            var result = enumerator.CreateClassEnumerator(ref category, out monikers, 0);
            Marshal.ThrowExceptionForHR(result);
            if (monikers is null)
            {
                return [];
            }

            var devices = new List<CameraDevice>();
            var one = new IMoniker[1];
            while (monikers.Next(1, one, IntPtr.Zero) == 0)
            {
                try
                {
                    devices.Add(Describe(one[0], devices.Count));
                }
                finally
                {
                    Marshal.ReleaseComObject(one[0]);
                }
            }

            return devices;
        }
        finally
        {
            if (monikers is not null)
            {
                Marshal.ReleaseComObject(monikers);
            }

            Marshal.ReleaseComObject(enumerator);
        }
    }

    private static CameraDevice Describe(IMoniker moniker, int index)
    {
        var bagInterface = PropertyBagInterface;
        moniker.BindToStorage(null!, null, ref bagInterface, out var bagObject);
        var bag = (IPropertyBag)bagObject;
        try
        {
            var name = Read(bag, "FriendlyName");
            return new CameraDevice(index, string.IsNullOrWhiteSpace(name) ? $"Camera {index}" : name,
                Read(bag, "DevicePath"));
        }
        finally
        {
            Marshal.ReleaseComObject(bag);
        }
    }

    private static string? Read(IPropertyBag bag, string property) =>
        bag.Read(property, out var value, IntPtr.Zero) == 0 && value is string text && text.Length > 0 ? text : null;

    [ComImport]
    [Guid("29840822-5B84-11D0-BD3B-00A0C911CE86")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICreateDevEnum
    {
        [PreserveSig]
        int CreateClassEnumerator(ref Guid deviceClass, out IEnumMoniker? enumerator, int flags);
    }

    [ComImport]
    [Guid("55272A00-42CB-11CE-8135-00AA004BB851")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyBag
    {
        [PreserveSig]
        int Read([MarshalAs(UnmanagedType.LPWStr)] string propertyName, out object? value, IntPtr errorLog);

        [PreserveSig]
        int Write([MarshalAs(UnmanagedType.LPWStr)] string propertyName, ref object value);
    }
}
