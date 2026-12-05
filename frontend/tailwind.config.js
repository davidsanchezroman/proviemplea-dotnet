/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      colors: {
        primary: '#4198B4',
        secondary: '#0F243E',
        success: '#22C55E',
        warning: '#F59E0B',
        error: '#EF4444',
      },
      fontFamily: {
        sans: ['Raleway', 'sans-serif'],
        display: ['Raleway', 'sans-serif'],
      },
    },
  },
  plugins: [],
}