using System;
using System.Text;
using MemoryPack;

/*
 * Unity client 체크 사항
 *  공통 라이브러리 코드가 들어있는 폴더의 Assembly Definition (.asmdef) 설정에서 **Allow 'unsafe' Code**를 반드시 체크!
 *  .NET Standard 2.0 이상 및 Unity 2020/2021/2022/Unity 6, IL2CPP 빌드 모두에서 별도의 조건부 컴파일(#if) 없이 100% 동일하게 컴파일
 */

namespace Common.DTO
{

    // string은 ref 를 넘기지 않도록~

    // 512바이트 고정 UTF-8 문자열
    [MemoryPackable]
    public unsafe partial struct Utf8String512
    {
        public ushort Length;
        public fixed byte Buffer[512]; // 순수 C# Unmanaged 버퍼

        public Utf8String512(string text)
        {
            Set(text);
        }

        // [SET] string 입력 (Unity / .NET 공통, Zero-GC)
        public void Set(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Length = 0;
                return;
            }

            fixed (char* pText = text)
            fixed (byte* pBuf = Buffer)
            {
                // 최대 512바이트까지만 UTF-8로 기록
                Length = (ushort)Encoding.UTF8.GetBytes(pText, text.Length, pBuf, 512);
            }
        }

        // [SET] Span 입력 (최신 C# 코드용)
        public void Set(ReadOnlySpan<char> text)
        {
            if (text.IsEmpty)
            {
                Length = 0;
                return;
            }

            fixed (char* pText = text)
            fixed (byte* pBuf = Buffer)
            {
                Length = (ushort)Encoding.UTF8.GetBytes(pText, text.Length, pBuf, 512);
            }
        }

        // [GET 1] string 변환 (필요 시에만 사용)
        public override readonly string ToString()
        {
            if (Length == 0) return string.Empty;

            fixed (byte* pBuf = Buffer)
            {
                return Encoding.UTF8.GetString(pBuf, Length);
            }
        }

        // [GET 2] Span으로 읽기 (Zero Allocation 비교용)
        public readonly ReadOnlySpan<byte> AsSpan()
        {
            fixed (byte* pBuf = Buffer)
            {
                return new ReadOnlySpan<byte>(pBuf, Length);
            }
        }
    }

    // 64바이트 고정 UTF-8 문자열
    [MemoryPackable]
    public unsafe partial struct Utf8String64
    {
        public ushort Length;
        public fixed byte Buffer[64];

        

        public Utf8String64(string text)
        {
            Set(text);
        }

        public void Set(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Length = 0;
                return;
            }

            fixed (char* pText = text)
            fixed (byte* pBuf = Buffer)
            {
                Length = (ushort)Encoding.UTF8.GetBytes(pText, text.Length, pBuf, 64);
            }
        }

        public override readonly string ToString()
        {
            if (Length == 0) return string.Empty;

            fixed (byte* pBuf = Buffer)
            {
                return Encoding.UTF8.GetString(pBuf, Length);
            }
        }

        public readonly ReadOnlySpan<byte> AsSpan()
        {
            fixed (byte* pBuf = Buffer)
            {
                return new ReadOnlySpan<byte>(pBuf, Length);
            }
        }
    }

    // 32바이트 고정 UTF-8 문자열
    [MemoryPackable]
    public unsafe partial struct Utf8String32
    {
        public ushort Length;
        public fixed byte Buffer[32];

        public Utf8String32(string text)
        {
            Set(text);
        }

        public void Set(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Length = 0;
                return;
            }

            fixed (char* pText = text)
            fixed (byte* pBuf = Buffer)
            {
                Length = (ushort)Encoding.UTF8.GetBytes(pText, text.Length, pBuf, 32);
            }
        }

        public override readonly string ToString()
        {
            if (Length == 0) return string.Empty;

            fixed (byte* pBuf = Buffer)
            {
                return Encoding.UTF8.GetString(pBuf, Length);
            }
        }

        public readonly ReadOnlySpan<byte> AsSpan()
        {
            fixed (byte* pBuf = Buffer)
            {
                return new ReadOnlySpan<byte>(pBuf, Length);
            }
        }
    }

    // 32바이트 고정 UTF-8 문자열
    [MemoryPackable]
    public unsafe partial struct Utf8String16
    {
        public ushort Length;
        public fixed byte Buffer[16];

        public Utf8String16(string text)
        {
            Set(text);
        }

        public void Set(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Length = 0;
                return;
            }

            fixed (char* pText = text)
            fixed (byte* pBuf = Buffer)
            {
                Length = (ushort)Encoding.UTF8.GetBytes(pText, text.Length, pBuf, 16);
            }
        }

        public override readonly string ToString()
        {
            if (Length == 0) return string.Empty;

            fixed (byte* pBuf = Buffer)
            {
                return Encoding.UTF8.GetString(pBuf, Length);
            }
        }

        public readonly ReadOnlySpan<byte> AsSpan()
        {
            fixed (byte* pBuf = Buffer)
            {
                return new ReadOnlySpan<byte>(pBuf, Length);
            }
        }
    }
}
