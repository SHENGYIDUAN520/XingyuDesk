using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;

namespace Xingyu {
    // Use the WinRT operation directly: the desktop framework compiler does not
    // require Windows SDK projections. Late completions must also release handles.
    static class WindowsRead {
        public static async Task<T> Result<T>(IAsyncOperation<T> operation,int timeout=2500){
            var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=delegate(IAsyncOperation<T> info,AsyncStatus state){
                try{
                    T value=info.GetResults();
                    if(!done.TrySetResult(value)){
                        var late=value as IDisposable;
                        if(late!=null)late.Dispose();
                    }
                }catch(Exception e){done.TrySetException(e);}
                finally{try{info.Close();}catch{}}
            };
            using(var timer=new CancellationTokenSource()){
                if(await Task.WhenAny(done.Task,Task.Delay(timeout,timer.Token)).ConfigureAwait(false)!=done.Task&&done.TrySetCanceled()){
                    try{operation.Cancel();}catch{}
                    throw new TimeoutException();
                }
                timer.Cancel();
                return await done.Task.ConfigureAwait(false);
            }
        }
    }
}
