use std::fs::{self, OpenOptions};
use std::io;
use std::os::windows::fs::OpenOptionsExt;
use std::path::{Path, PathBuf};
use std::thread;
use std::time::{Duration, SystemTime, UNIX_EPOCH};

use windows::core::PCWSTR;
use windows::Win32::Storage::FileSystem::GetDiskFreeSpaceExW;

use crate::error::{to_wide_null, WinError, WinResult};

const FILE_SHARE_READ_WRITE_DELETE: u32 = 0x0000_0001 | 0x0000_0002 | 0x0000_0004;

/// Converts an absolute Windows path to extended-length (`\\?\` / `\\?\UNC\`) form for long paths (>260 chars).
pub fn to_extended_path(path: &Path) -> PathBuf {
    let s = path.to_string_lossy();
    if s.starts_with(r"\\?\") {
        return path.to_path_buf();
    }
    let normalized = s.replace('/', "\\");
    if let Some(unc_tail) = normalized.strip_prefix(r"\\") {
        return PathBuf::from(format!(r"\\?\UNC\{unc_tail}"));
    }
    if normalized.len() >= 2 && normalized.as_bytes()[1] == b':' {
        return PathBuf::from(format!(r"\\?\{normalized}"));
    }
    path.to_path_buf()
}

/// Copies a file allowing shared access (`FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE`)
/// so files opened by running applications/games can still be backed up safely with retries.
pub fn copy_file_shared_with_retry(src: &Path, dst: &Path, max_retries: u32) -> WinResult<u64> {
    if let Some(parent) = dst.parent() {
        fs::create_dir_all(to_extended_path(parent)).map_err(|e| WinError::Io {
            op: "create_dir_all",
            source: e,
        })?;
    }

    let src_ext = to_extended_path(src);
    let dst_ext = to_extended_path(dst);
    let attempts = max_retries.max(1);
    let mut last_err: Option<io::Error> = None;

    for attempt in 0..attempts {
        let copy_attempt = (|| -> io::Result<u64> {
            let mut reader = OpenOptions::new()
                .read(true)
                .share_mode(FILE_SHARE_READ_WRITE_DELETE)
                .open(&src_ext)?;
            let mut writer = OpenOptions::new()
                .write(true)
                .create(true)
                .truncate(true)
                .share_mode(FILE_SHARE_READ_WRITE_DELETE)
                .open(&dst_ext)?;
            let bytes = io::copy(&mut reader, &mut writer)?;
            if let Ok(meta) = reader.metadata() {
                if let Ok(mtime) = meta.modified() {
                    let _ = writer.set_modified(mtime);
                }
            }
            Ok(bytes)
        })();

        match copy_attempt {
            Ok(bytes) => return Ok(bytes),
            Err(err) => {
                last_err = Some(err);
                if attempt + 1 < attempts {
                    thread::sleep(Duration::from_millis(200 * u64::from(attempt + 1)));
                }
            }
        }
    }

    Err(WinError::Io {
        op: "copy_file_shared_with_retry",
        source: last_err.unwrap_or_else(|| io::Error::other("Unknown file copy error")),
    })
}

/// Checks if a directory is writable by creating and deleting a unique probe file.
pub fn is_directory_writable(dir: &Path) -> WinResult<()> {
    let dir_ext = to_extended_path(dir);
    if !dir_ext.exists() {
        fs::create_dir_all(&dir_ext).map_err(|e| WinError::Io {
            op: "create_dir_all(probe)",
            source: e,
        })?;
    }
    let nonce = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_nanos())
        .unwrap_or(0);
    let probe = dir_ext.join(format!(
        ".clearcore_write_test_{}_{}",
        std::process::id(),
        nonce
    ));

    fs::write(&probe, b"ok").map_err(|e| WinError::Io {
        op: "write(probe)",
        source: e,
    })?;
    let _ = fs::remove_file(&probe);
    Ok(())
}

/// Queries free bytes available to the current user for the volume containing `dir`.
pub fn free_disk_space(dir: &Path) -> WinResult<u64> {
    let wide = to_wide_null(&dir.to_string_lossy());
    let mut free_bytes_avail: u64 = 0;
    // SAFETY: wide is NUL-terminated UTF-16 and free_bytes_avail is valid writable memory.
    unsafe {
        GetDiskFreeSpaceExW(
            PCWSTR(wide.as_ptr()),
            Some(&mut free_bytes_avail),
            None,
            None,
        )
    }
    .map_err(|e| WinError::WinApi {
        op: "GetDiskFreeSpaceExW",
        source: e,
    })?;
    Ok(free_bytes_avail)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn extended_path_handles_drive_and_unc() {
        let p = Path::new(r"C:\Users\Test\Документы\save.dat");
        assert_eq!(
            to_extended_path(p),
            PathBuf::from(r"\\?\C:\Users\Test\Документы\save.dat")
        );

        let unc = Path::new(r"\\server\share\file.txt");
        assert_eq!(
            to_extended_path(unc),
            PathBuf::from(r"\\?\UNC\server\share\file.txt")
        );
    }

    #[test]
    fn write_probe_and_shared_copy_work() {
        let temp_root =
            std::env::temp_dir().join(format!("clearcore_win_test_{}", uuid::Uuid::new_v4()));
        is_directory_writable(&temp_root).expect("temp_root should be writable");

        let src = temp_root.join("Папка с пробелом").join("source.bin");
        let dst = temp_root.join("Копия").join("dest.bin");
        fs::create_dir_all(src.parent().expect("parent")).expect("mkdir src");
        fs::write(&src, b"hello clearcore").expect("write src");

        let copied = copy_file_shared_with_retry(&src, &dst, 3).expect("copy_file_shared");
        assert_eq!(copied, 15);
        assert_eq!(fs::read(&dst).expect("read dst"), b"hello clearcore");

        let free = free_disk_space(&temp_root).expect("free_disk_space");
        assert!(free > 0);

        let _ = fs::remove_dir_all(&temp_root);
    }
}
