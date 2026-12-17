/** @type {import('tailwindcss').Config} */
module.exports = {
  content: ['./src/**/*.{html,ts}'],
  // The public newspaper uses hand-written vintage CSS; Tailwind preflight is limited to keep it intact.
  corePlugins: { preflight: true },
  theme: {
    extend: {
      colors: {
        ink: '#1C1B18',
        paper: '#F5F0E3',
        vintage: { red: '#812D25', brown: '#695845', cream: '#FBF8F0' }
      },
      fontFamily: {
        blackletter: ['UnifrakturMaguntia', 'serif'],
        display: ['"Playfair Display"', 'Georgia', 'serif'],
        serif: ['"Libre Baskerville"', 'Georgia', 'serif']
      }
    }
  },
  plugins: []
};
