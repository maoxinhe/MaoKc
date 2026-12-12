import Layout from '@/layouts/index.vue';

const IFrame = () => import('@/layouts/components/FrameBlank.vue');

export default [
  {
    path: '/frame',
    name: 'Frame',
    component: Layout,
    redirect: '/frame/doc',
    meta: {
      icon: 'earth',
      title: '链接',
      roleCode: ['admin', 'user']
    },

    children: [
      {
        path: 'MKC',
        name: 'MKC',
        component: IFrame,
        meta: {
          frameSrc: 'https://mkc.camzy.demo',
          frameBlank: true,
          title: 'Maio KC 文档',
          icon: 'book',
          roleCode: ['admin', 'user']
        },
      },
      {
        path: 'MSLUser',
        name: 'MSLUser',
        component: IFrame,
        meta: {
          frameSrc: 'https://user.mslmc.net',
          frameBlank: true,
          title: 'MSL 用户中心',
          icon: 'user-arrow-left',
          roleCode: ['admin', 'user']
        },
      },
    ],
  },
];
