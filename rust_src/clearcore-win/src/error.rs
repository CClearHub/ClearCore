use thiserror::Error;

pub type WinResult<T> = Result<T, WinError>;

#[derive(Debug, Error)]
pub enum WinError {
    #[error("Windows API error in {op}: {source}")]
    WinApi {
        op: &'static str,
        #[source]
        source: windows::core::Error,
    },

    #[error("I/O error in {op}: {source}")]
    Io {
        op: &'static str,
        #[source]
        source: std::io::Error,
    },

    #[error("UTF-16 decoding error in {op}: {message}")]
    Utf16 { op: &'static str, message: String },

    #[error("Registry error ({key}): {message}")]
    Registry { key: String, message: String },

    #[error("Process `{program}` exited with code {code}: {stderr}")]
    CommandFailed {
        program: String,
        code: i32,
        stderr: String,
    },

    #[error("Invalid argument for {op}: {message}")]
    InvalidArg { op: &'static str, message: String },
}

pub(crate) fn to_wide_null(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

pub(crate) fn utf16_slice_to_string(buf: &[u16]) -> String {
    let end = buf.iter().position(|&c| c == 0).unwrap_or(buf.len());
    String::from_utf16_lossy(&buf[..end])
}
