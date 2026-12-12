import Layout from '@/layouts/index.vue';

const IFrame = () => import('@/layouts/components/FrameBlank.vue');

export default [
  {
    path: '/frame',
    name: 'Frame',
    component: Layout,
    redirect: '/frame/MSLUser',
    meta: {
      icon: 'earth',
      title: '链接',
      roleCode: ['admin', 'user']
    },

    children: [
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
