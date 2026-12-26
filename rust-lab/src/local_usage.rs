//! Extract billing metadata only. Serde skips content, tool results and attachments.
use serde::Deserialize;
use serde_json::Value;
use std::io::{self, BufRead, BufReader, Read};

#[derive(Deserialize, Default)]
#[serde(default)]
struct Counts {
    input_tokens: Value,
    output_tokens: Value,
    cache_creation_input_tokens: Value,
    cache_read_input_tokens: Value,
    total: Value,
}
#[derive(Deserialize, Default)]
#[serde(default)]
struct Message {
    id: Value,
    usage: Option<Counts>,
}
#[derive(Deserialize, Default)]
#[serde(default)]
struct Claude {
    r#type: String,
    timestamp: String,
    message: Option<Message>,
}
#[derive(Deserialize, Default)]
#[serde(default)]
struct Gemini {
    r#type: String,
    timestamp: String,
    id: Value,
    tokens: Option<Counts>,
}
#[derive(Deserialize)]
struct Session {
    #[serde(default)]
    messages: Vec<Gemini>,
}

fn number(v: &Value) -> i64 {
    v.as_i64()
        .or_else(|| v.as_str()?.trim().parse().ok())
        .filter(|n| (1..1_000_000_000).contains(n))
        .unwrap_or(0)
}
fn identifier(v: Value) -> String {
    match v {
        Value::String(s) => s,
        Value::Number(n) => n.to_string(),
        _ => String::new(),
    }
}
type Row = (String, String, i64);
impl Claude {
    fn row(self) -> Option<Row> {
        if self.r#type != "assistant" {
            return None;
        }
        let msg = self.message?;
        let c = msg.usage?;
        let count = number(&c.input_tokens)
            + number(&c.output_tokens)
            + number(&c.cache_creation_input_tokens)
            + number(&c.cache_read_input_tokens);
        (count > 0).then(|| (self.timestamp, identifier(msg.id), count))
    }
}
impl Gemini {
    fn row(self) -> Option<Row> {
        if self.r#type != "gemini" {
            return None;
        }
        let count = number(&self.tokens?.total);
        (count > 0).then(|| (self.timestamp, identifier(self.id), count))
    }
}
fn clean(line: &[u8]) -> &[u8] {
    line.strip_prefix(b"\xef\xbb\xbf").unwrap_or(line)
}
fn scan(
    reader: impl Read,
    agent: i32,
    document: bool,
    mut report: impl FnMut(Row),
) -> io::Result<bool> {
    if document {
        let mut data = Vec::new();
        reader.take(2_000_001).read_to_end(&mut data)?;
        if data.len() > 2_000_000 || agent != 2 {
            return Ok(false);
        }
        let Ok(session) = serde_json::from_slice::<Session>(clean(&data)) else {
            return Ok(false);
        };
        for row in session.messages.into_iter().filter_map(Gemini::row) {
            report(row)
        }
        return Ok(true);
    }
    let mut stream = BufReader::new(reader);
    let mut line = Vec::new();
    let mut complete = true;
    let key: &[u8] = if agent == 1 {
        br#""usage""#
    } else {
        br#""tokens""#
    };
    loop {
        line.clear();
        let n = stream
            .by_ref()
            .take(2_097_153)
            .read_until(b'\n', &mut line)?;
        if n == 0 {
            break;
        }
        if n > 2_097_152 {
            complete = false;
            if !line.ends_with(b"\n") {
                stream.skip_until(b'\n')?;
            }
            continue;
        }
        if !line.windows(key.len()).any(|s| s == key) {
            continue;
        }
        let parsed = if agent == 1 {
            serde_json::from_slice::<Claude>(clean(&line)).map(Claude::row)
        } else {
            serde_json::from_slice::<Gemini>(clean(&line)).map(Gemini::row)
        };
        match parsed {
            Ok(Some(row)) => report(row),
            Ok(None) => {}
            Err(_) => complete = false,
        }
    }
    Ok(complete)
}

/// # Safety
/// Caller pins the synchronous file handle and callback for the entire scan.
/// Both UTF-16 buffers are valid only inside the callback.
#[no_mangle]
pub unsafe extern "C" fn isla_agent_usage(
    handle: std::os::windows::io::RawHandle,
    agent: i32,
    document: i32,
    length: i64,
    accept: unsafe extern "C" fn(*const u16, i32, *const u16, i32, i64) -> i32,
) -> i32 {
    use std::os::windows::io::BorrowedHandle;
    if handle.is_null()
        || handle == windows_sys::Win32::Foundation::INVALID_HANDLE_VALUE
        || !(1..=2).contains(&agent)
        || !(0..=32_000_000).contains(&length)
    {
        return 0;
    }
    let Ok(owned) = BorrowedHandle::borrow_raw(handle).try_clone_to_owned() else {
        return 0;
    };
    let file = std::fs::File::from(owned);
    let mut valid = true;
    let result = scan(
        file.take(length as u64),
        agent,
        document != 0,
        |(timestamp, id, count)| {
            if timestamp.is_empty() {
                return;
            }
            let t: Vec<u16> = timestamp.encode_utf16().collect();
            let id: Vec<u16> = id.encode_utf16().collect();
            valid &= accept(
                t.as_ptr(),
                t.len() as i32,
                id.as_ptr(),
                id.len() as i32,
                count,
            ) != 0;
        },
    );
    (valid && result.unwrap_or(false)) as i32
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn claude_cache_and_invalid_lines() {
        let data=br#"{"usage":
{"type":"assistant","message":{"id":"a","usage":{"input_tokens":"12","output_tokens":8,"cache_creation_input_tokens":2,"cache_read_input_tokens":4},"content":"ignored"},"timestamp":"t"}
{"type":"user","message":{"usage":{"output_tokens":100}}}"#;
        let mut rows = vec![];
        assert!(!scan(&data[..], 1, false, |r| rows.push(r)).unwrap());
        assert_eq!(rows, vec![("t".into(), "a".into(), 26)]);
    }
    #[test]
    fn gemini_both_formats() {
        let row = r#"{"type":"gemini","id":1,"timestamp":"t","tokens":{"total":43}}"#;
        for (input, doc) in [
            (row.to_string(), false),
            (format!(r#"{{"messages":[{row}]}}"#), true),
        ] {
            let mut rows = vec![];
            assert!(scan(input.as_bytes(), 2, doc, |r| rows.push(r)).unwrap());
            assert_eq!(rows, vec![("t".into(), "1".into(), 43)]);
        }
    }
    #[test]
    fn oversized_line_resumes() {
        let data = format!(
            "{}\n{}\n",
            "a".repeat(2_100_000),
            r#"{"type":"gemini","timestamp":"t","tokens":{"total":9}}"#
        );
        let mut hits = 0;
        assert!(!scan(data.as_bytes(), 2, false, |_| hits += 1).unwrap());
        assert_eq!(hits, 1);
    }
}
