//! Makes sure that the other end is a program of the same user. Anyone on the machine can take the name of the pipe
//! first, and what the app sends can hold passwords.

use std::io;

fn accept(same_user: bool) -> io::Result<()> {
    if same_user {
        return Ok(());
    }
    Err(io::Error::new(
        io::ErrorKind::PermissionDenied,
        "it belongs to another user",
    ))
}

#[cfg(unix)]
pub fn check(connection: &tokio::net::UnixStream) -> io::Result<()> {
    accept(connection.peer_cred()?.uid() == rustix::process::geteuid().as_raw())
}

/// Compares the owner of the pipe with the one this process gives to what it makes, as .NET does.
#[cfg(windows)]
pub fn check(connection: &tokio::net::windows::named_pipe::NamedPipeClient) -> io::Result<()> {
    use std::{os::windows::io::AsRawHandle, ptr::null_mut};
    use windows_sys::Win32::{
        Foundation::{CloseHandle, ERROR_SUCCESS, LocalFree},
        Security::{
            Authorization::{GetSecurityInfo, SE_KERNEL_OBJECT},
            EqualSid, GetTokenInformation, OWNER_SECURITY_INFORMATION, TOKEN_OWNER, TOKEN_QUERY,
            TokenOwner,
        },
        System::Threading::{GetCurrentProcess, OpenProcessToken},
    };

    // A TOKEN_OWNER and the SID behind it, which has at most 68 bytes. `u64` aligns it.
    let mut own = [0u64; 16];
    let mut length = 0;
    let mut token = null_mut();
    // SAFETY: every pointer is to a local that outlives the call, and `own` is passed with its size.
    unsafe {
        if OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token) == 0 {
            return Err(io::Error::last_os_error());
        }
        let size = size_of_val(&own) as u32;
        let read = GetTokenInformation(
            token,
            TokenOwner,
            own.as_mut_ptr().cast(),
            size,
            &mut length,
        );
        let error = io::Error::last_os_error();
        CloseHandle(token);
        if read == 0 {
            return Err(error);
        }
    }

    let mut owner = null_mut();
    let mut descriptor = null_mut();
    // SAFETY: the handle is open while `connection` lives, `owner` points into `descriptor`, which is freed last,
    // and `own` was filled above.
    let same = unsafe {
        let error = GetSecurityInfo(
            connection.as_raw_handle(),
            SE_KERNEL_OBJECT,
            OWNER_SECURITY_INFORMATION,
            &mut owner,
            null_mut(),
            null_mut(),
            null_mut(),
            &mut descriptor,
        );
        if error != ERROR_SUCCESS {
            return Err(io::Error::from_raw_os_error(error as i32));
        }
        let same = EqualSid(owner, (*own.as_ptr().cast::<TOKEN_OWNER>()).Owner) != 0;
        LocalFree(descriptor);
        same
    };
    accept(same)
}
