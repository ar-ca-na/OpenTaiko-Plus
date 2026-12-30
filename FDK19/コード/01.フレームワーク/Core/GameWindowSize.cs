using System;

namespace SampleFramework
{
	public static class GameWindowSize
	{
		/// <summary>論理画面の大きさ。プログラムとスキンの座標はすべてこの大きさで書いてある。</summary>
		public const int Width = 1280;
		public const int Height = 720;

		/// <summary>実際に描く大きさ。論理座標からの変換は CTexture が描く直前に行う。</summary>
		public const int RenderWidth = 1920;
		public const int RenderHeight = 1080;
		/// <summary>論理座標 → 実際の画素の倍率。</summary>
		public const float RenderScale = (float)RenderWidth / Width;
	}
}
