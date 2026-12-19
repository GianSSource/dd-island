//! Read newest records first. No full-size JSONL tail or UTF-16 copy.
use std::io::{self, Read, Seek, SeekFrom};
const BLOCK: usize = 16 * 1024;
const LIMIT: u64 = 2 * 1024 * 1024;
const MAX_LINE: usize = 3 * 32768; // Worst-case UTF-8 for 32768 UTF-16 units.

pub fn newest<T>(
    reader: &mut (impl Read + Seek),
    mut parse: impl FnMut(&[u8]) -> Option<T>,
) -> io::Result<Option<T>> {
    let mut end = reader.seek(SeekFrom::End(0))?;
    let floor = end.saturating_sub(LIMIT);
    let mut block = [0; BLOCK];
    let mut line = Vec::new();
    let mut overflow = false;
    let mut visit = |row: &mut Vec<u8>| {
        if row.is_empty() {
            return None;
        }
        row.reverse();
        let bytes = row.strip_prefix(b"\xef\xbb\xbf").unwrap_or(row);
        parse(bytes)
    };
    while end > floor {
        let len = (end - floor).min(BLOCK as u64) as usize;
        end -= len as u64;
        reader.seek(SeekFrom::Start(end))?;
        reader.read_exact(&mut block[..len])?;
        for &byte in block[..len].iter().rev() {
            if byte == b'\n' {
                if !overflow {
                    if let Some(hit) = visit(&mut line) {
                        return Ok(Some(hit));
                    }
                }
                line.clear();
                overflow = false;
            } else if line.len() < MAX_LINE {
                line.push(byte)
            } else {
                overflow = true;
            }
        }
    }
    Ok(if overflow { None } else { visit(&mut line) })
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::Cursor;
    fn scan(data: Vec<u8>) -> Option<String> {
        newest(&mut Cursor::new(data), |s| {
            s.strip_prefix(b"ok:")
                .map(|v| String::from_utf8_lossy(v).into_owned())
        })
        .unwrap()
    }
    #[test]
    fn boundaries() {
        assert_eq!(
            scan(b"\xef\xbb\xbfok:first".to_vec()).as_deref(),
            Some("first")
        );
        assert_eq!(
            scan(b"ok:first\nok:latest\nincomplete".to_vec()).as_deref(),
            Some("latest")
        );
        for n in BLOCK - 10..BLOCK + 2 {
            assert_eq!(
                scan(format!("ok:a\nok:é\n{}", "x".repeat(n)).into_bytes()).as_deref(),
                Some("é")
            );
        }
    }
    #[test]
    fn limits() {
        assert_eq!(
            scan(format!("ok:old\nok:{}", "a".repeat(MAX_LINE)).into_bytes()).as_deref(),
            Some("old")
        );
        assert_eq!(
            scan(format!("ok:outside\n{}", "z".repeat(LIMIT as usize)).into_bytes()),
            None
        );
    }
}
