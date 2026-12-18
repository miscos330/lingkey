import { defineConfig } from 'vitepress'

const repo = 'https://github.com/miscos330/lingkey'

export default defineConfig({
  title: 'LingKey 灵钥',
  description: 'Open-source, self-hosted software licensing: license keys, device activation, offline licenses and signed downloads.',
  base: process.env.DOCS_BASE ?? '/lingkey/',
  cleanUrls: true,
  lastUpdated: true,
  head: [['meta', { name: 'theme-color', content: '#4f46e5' }]],
  themeConfig: {
    nav: [
      { text: 'Guide', link: '/getting-started' },
      { text: '中文', link: '/zh/getting-started' },
      { text: 'Releases', link: `${repo}/releases` },
    ],
    sidebar: [
      {
        text: 'Guide',
        items: [
          { text: 'Getting started', link: '/getting-started' },
          { text: 'Production deployment', link: '/deploy' },
          { text: 'Add licensing to your app', link: '/integration' },
          { text: 'Features in depth', link: '/features' },
        ],
      },
      {
        text: 'Reference',
        items: [
          { text: 'HTTP API', link: '/api' },
          { text: 'Protocol v2', link: '/protocol-v2' },
          { text: 'Security model', link: '/security-and-fixes' },
        ],
      },
      {
        text: '中文',
        items: [
          { text: '快速开始', link: '/zh/getting-started' },
          { text: '生产部署', link: '/deploy.zh-CN' },
          { text: '给软件接入授权', link: '/zh/integration' },
          { text: '功能详解', link: '/features.zh-CN' },
        ],
      },
    ],
    socialLinks: [{ icon: 'github', link: repo }],
    editLink: { pattern: `${repo}/edit/main/docs/:path`, text: 'Edit this page on GitHub' },
    search: { provider: 'local' },
    footer: { message: 'Released under the Apache-2.0 License.', copyright: 'LingKey contributors' },
  },
})
