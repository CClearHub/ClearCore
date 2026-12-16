use thiserror::Error;

pub type CoreResult<T> = Result<T, CoreError>;

#[derive(Debug, Error)]
pub enum CoreError {
    #[error("Windows layer error: {0}")]
    Win(#[from] clearcore_win::WinError),

    #[error("I/O error ({context}): {source}")]
    Io {
        context: String,
        #[source]
        source: std::io::Error,
    },

    #[error("JSON serialization error ({context}): {source}")]
    Json {
        context: String,
        #[source]
        source: serde_json::Error,
    },

    #[error("Storage directory `{path}` is not writable: {reason}")]
    StorageNotWritable { path: String, reason: String },

    #[error("Invalid configuration or argument: {0}")]
    InvalidInput(String),
}
