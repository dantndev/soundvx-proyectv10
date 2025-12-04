#if WINDOWS
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using IComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace SoundVX.Platforms.Windows
{
    public class NativeDragService
    {
        [DllImport("ole32.dll", PreserveSig = false)]
        private static extern void DoDragDrop(IComDataObject pDataObj, IDropSource pDropSource, int dwOKEffects, out int pdwEffect);

        [DllImport("ole32.dll")]
        private static extern int OleInitialize(IntPtr pvReserved);

        public void StartNativeDrag(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return;

            // We must run this on the UI thread or a thread that has OLE initialized.
            // MAUI UI thread is STA.

            // NOTE: DoDragDrop is a blocking call. This will freeze the UI until the drop is done.
            // This is expected for native drag operations.

            // 1. Create the DataObject using WinForms helper (available because of UseWindowsForms=true)
            var dataObject = new DataObject();
            var files = new System.Collections.Specialized.StringCollection();
            files.Add(filePath);
            dataObject.SetFileDropList(files);

            // 2. Wrap it in a DropSource
            var dropSource = new DropSource();

            // 3. Initiate Drag
            try
            {
                // Ensure OLE is initialized (MAUI should do this, but safe to call)
                // OleInitialize(IntPtr.Zero); // Often returns S_FALSE if already init

                int finalEffect;
                DoDragDrop((IComDataObject)dataObject, dropSource, (int)(DragDropEffects.Copy | DragDropEffects.Link), out finalEffect);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Native Drag Failed: " + ex.Message);
            }
        }

        // Custom IDropSource implementation
        [ComVisible(true)]
        public class DropSource : IDropSource
        {
            public int QueryContinueDrag(int fEscapePressed, int grfKeyState)
            {
                // S_OK = 0, DRAGDROP_S_DROP = 0x00040100, DRAGDROP_S_CANCEL = 0x00040101

                // Escape pressed?
                if (fEscapePressed != 0)
                    return 0x00040101; // DRAGDROP_S_CANCEL

                // Left button (1) or Right button (2) not pressed?
                // grfKeyState: MK_LBUTTON=1, MK_RBUTTON=2, MK_SHIFT=4, MK_CONTROL=8
                if ((grfKeyState & (1 | 2)) == 0)
                    return 0x00040100; // DRAGDROP_S_DROP

                return 0; // S_OK
            }

            public int GiveFeedback(int dwEffect)
            {
                return 0x00040102; // DRAGDROP_S_USEDEFAULTCURSORS
            }
        }

        [ComImport]
        [Guid("00000121-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IDropSource
        {
            [PreserveSig]
            int QueryContinueDrag(int fEscapePressed, int grfKeyState);

            [PreserveSig]
            int GiveFeedback(int dwEffect);
        }
    }
}
#endif
